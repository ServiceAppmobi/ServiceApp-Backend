using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ServiceApp.MobileApi;

// Stripe via REST (no Stripe.net): same operations/parameters the legacy
// ReceptionistController made through Stripe.net 39, same config key names
// (LegacyConfig.StripeAccount). Secret value only from configuration/env.
public class StripeApiException : Exception
{
    public int StatusCode { get; }
    public StripeApiException(int statusCode, string message) : base(message) =>
        StatusCode = statusCode;
}

public record StripeCustomer(string Id, string? Email, bool Deleted);
public record StripeSubscription(string Id, string? Status, bool CancelAtPeriodEnd,
    long? CurrentPeriodEnd, string? CustomerId, string? ItemId, string? PriceId,
    string? PaymentIntentClientSecret, IReadOnlyDictionary<string, string> Metadata);
public record StripeCheckoutSession(string Id, string? Url);

public interface IStripeClient
{
    bool IsConfigured { get; }
    Task<StripeCustomer> GetCustomerAsync(string customerId);
    Task<StripeCustomer> CreateCustomerAsync(string? email, string tenantId, string idempotencyKey);
    Task<List<StripeCustomer>> ListCustomersByEmailAsync(string email, int limit = 10);
    Task<string?> CreateEphemeralKeyAsync(string customerId);
    Task<StripeSubscription> GetSubscriptionAsync(string subscriptionId, bool expandPaymentIntent = false);
    Task<StripeSubscription> CreateSubscriptionAsync(string customerId, string priceId,
        IReadOnlyDictionary<string, string> metadata, string idempotencyKey);
    Task<StripeSubscription> UpdateSubscriptionAsync(string subscriptionId, string? itemId,
        string? priceId, bool? cancelAtPeriodEnd,
        IReadOnlyDictionary<string, string>? metadata, bool expandPaymentIntent = false);
    Task<StripeCheckoutSession> CreateCheckoutSessionAsync(string customerId, string priceId,
        IReadOnlyDictionary<string, string> metadata, string idempotencyKey);
}

public class StripeRestClient : IStripeClient
{
    private readonly Func<HttpClient> _httpFactory;
    private readonly LegacyConfig _cfg;
    private readonly string _baseUrl;

    public StripeRestClient(IHttpClientFactory factory, LegacyConfig cfg)
        : this(() => factory.CreateClient("stripe"), cfg, "https://api.stripe.com") { }
    public StripeRestClient(HttpClient http, LegacyConfig cfg, string baseUrl = "https://api.stripe.com")
        : this(() => http, cfg, baseUrl) { }
    private StripeRestClient(Func<HttpClient> httpFactory, LegacyConfig cfg, string baseUrl)
    { _httpFactory = httpFactory; _cfg = cfg; _baseUrl = baseUrl.TrimEnd('/'); }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_cfg.StripeAccount);

    private async Task<JsonElement> SendAsync(HttpMethod method, string path,
        List<KeyValuePair<string, string>>? form = null,
        string? idempotencyKey = null, string? stripeVersion = null)
    {
        var key = _cfg.StripeAccount;
        if (string.IsNullOrWhiteSpace(key))
            throw new StripeApiException(0, "Stripe API key is not configured.");
        using var req = new HttpRequestMessage(method, _baseUrl + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        if (!string.IsNullOrEmpty(idempotencyKey))
            req.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        if (!string.IsNullOrEmpty(stripeVersion))
            req.Headers.TryAddWithoutValidation("Stripe-Version", stripeVersion);
        if (form != null)
            req.Content = new FormUrlEncodedContent(form);
        using var resp = await _httpFactory().SendAsync(req);
        var body = await resp.Content.ReadAsStringAsync();
        JsonElement root;
        try { root = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body).RootElement.Clone(); }
        catch { root = JsonDocument.Parse("{}").RootElement.Clone(); }
        if (!resp.IsSuccessStatusCode)
        {
            var message = root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("error", out var err)
                && err.ValueKind == JsonValueKind.Object
                && err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String
                ? m.GetString()! : $"Stripe request failed (HTTP {(int)resp.StatusCode}).";
            throw new StripeApiException((int)resp.StatusCode, message);
        }
        return root;
    }

    private static List<KeyValuePair<string, string>> Form(
        params (string, string?)[] fields) =>
        fields.Where(f => f.Item2 != null)
            .Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2!)).ToList();
    private static void AddMetadata(List<KeyValuePair<string, string>> form, string prefix,
        IReadOnlyDictionary<string, string> metadata)
    {
        foreach (var kv in metadata)
            form.Add(new($"{prefix}[{kv.Key}]", kv.Value));
    }
    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static StripeCustomer ParseCustomer(JsonElement e) => new(
        Str(e, "id") ?? "", Str(e, "email"),
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty("deleted", out var d)
            && d.ValueKind == JsonValueKind.True);
    private static StripeSubscription ParseSubscription(JsonElement e)
    {
        string? itemId = null, priceId = null, piSecret = null;
        if (e.TryGetProperty("items", out var items)
            && items.TryGetProperty("data", out var data)
            && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
        {
            itemId = Str(data[0], "id");
            if (data[0].TryGetProperty("price", out var price)) priceId = Str(price, "id");
        }
        if (e.TryGetProperty("latest_invoice", out var invoice)
            && invoice.ValueKind == JsonValueKind.Object
            && invoice.TryGetProperty("payment_intent", out var pi)
            && pi.ValueKind == JsonValueKind.Object)
            piSecret = Str(pi, "client_secret");
        var metadata = new Dictionary<string, string>();
        if (e.TryGetProperty("metadata", out var meta) && meta.ValueKind == JsonValueKind.Object)
            foreach (var p in meta.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String) metadata[p.Name] = p.Value.GetString()!;
        return new StripeSubscription(
            Str(e, "id") ?? "", Str(e, "status"),
            e.TryGetProperty("cancel_at_period_end", out var cape)
                && cape.ValueKind == JsonValueKind.True,
            e.TryGetProperty("current_period_end", out var cpe)
                && cpe.ValueKind == JsonValueKind.Number ? cpe.GetInt64() : null,
            Str(e, "customer"), itemId, priceId, piSecret, metadata);
    }

    public async Task<StripeCustomer> GetCustomerAsync(string customerId) =>
        ParseCustomer(await SendAsync(HttpMethod.Get,
            "/v1/customers/" + Uri.EscapeDataString(customerId.Trim())));
    public async Task<StripeCustomer> CreateCustomerAsync(string? email, string tenantId,
        string idempotencyKey)
    {
        var form = Form(("email", string.IsNullOrWhiteSpace(email) ? null : email.Trim()),
            ("metadata[tenant_id]", tenantId));
        return ParseCustomer(await SendAsync(HttpMethod.Post, "/v1/customers", form, idempotencyKey));
    }
    public async Task<List<StripeCustomer>> ListCustomersByEmailAsync(string email, int limit = 10)
    {
        var root = await SendAsync(HttpMethod.Get,
            "/v1/customers?email=" + Uri.EscapeDataString(email) + "&limit=" + limit);
        var result = new List<StripeCustomer>();
        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            foreach (var c in data.EnumerateArray()) result.Add(ParseCustomer(c));
        return result;
    }
    public async Task<string?> CreateEphemeralKeyAsync(string customerId)
    {
        // Legacy: EphemeralKeyCreateOptions { Customer, StripeVersion 2020-08-27 }.
        var root = await SendAsync(HttpMethod.Post, "/v1/ephemeral_keys",
            Form(("customer", customerId)), stripeVersion: "2020-08-27");
        return Str(root, "secret");
    }
    public async Task<StripeSubscription> GetSubscriptionAsync(string subscriptionId,
        bool expandPaymentIntent = false)
    {
        var path = "/v1/subscriptions/" + Uri.EscapeDataString(subscriptionId.Trim())
            + (expandPaymentIntent ? "?expand[]=latest_invoice.payment_intent" : "");
        return ParseSubscription(await SendAsync(HttpMethod.Get, path));
    }
    public async Task<StripeSubscription> CreateSubscriptionAsync(string customerId, string priceId,
        IReadOnlyDictionary<string, string> metadata, string idempotencyKey)
    {
        var form = Form(
            ("customer", customerId),
            ("items[0][price]", priceId),
            ("payment_behavior", "default_incomplete"),
            ("payment_settings[save_default_payment_method]", "on_subscription"),
            ("expand[]", "latest_invoice.payment_intent"));
        AddMetadata(form, "metadata", metadata);
        return ParseSubscription(await SendAsync(HttpMethod.Post, "/v1/subscriptions",
            form, idempotencyKey));
    }
    public async Task<StripeSubscription> UpdateSubscriptionAsync(string subscriptionId,
        string? itemId, string? priceId, bool? cancelAtPeriodEnd,
        IReadOnlyDictionary<string, string>? metadata, bool expandPaymentIntent = false)
    {
        var form = new List<KeyValuePair<string, string>>();
        if (priceId != null)
        {
            if (!string.IsNullOrWhiteSpace(itemId))
                form.Add(new("items[0][id]", itemId));
            form.Add(new("items[0][price]", priceId));
            form.Add(new("proration_behavior", "create_prorations"));
        }
        if (cancelAtPeriodEnd.HasValue)
            form.Add(new("cancel_at_period_end", cancelAtPeriodEnd.Value ? "true" : "false"));
        if (metadata != null) AddMetadata(form, "metadata", metadata);
        if (expandPaymentIntent) form.Add(new("expand[]", "latest_invoice.payment_intent"));
        return ParseSubscription(await SendAsync(HttpMethod.Post,
            "/v1/subscriptions/" + Uri.EscapeDataString(subscriptionId.Trim()), form));
    }
    public async Task<StripeCheckoutSession> CreateCheckoutSessionAsync(string customerId,
        string priceId, IReadOnlyDictionary<string, string> metadata, string idempotencyKey)
    {
        var form = Form(
            ("customer", customerId),
            ("mode", "subscription"),
            ("success_url", "serviceapp://billing-success?plan=" + Uri.EscapeDataString(
                metadata.TryGetValue("plan_id", out var planId) ? planId : "")),
            ("cancel_url", "serviceapp://receptionist"),
            ("line_items[0][quantity]", "1"),
            ("line_items[0][price]", priceId));
        AddMetadata(form, "metadata", metadata);
        AddMetadata(form, "subscription_data[metadata]", metadata);
        var root = await SendAsync(HttpMethod.Post, "/v1/checkout/sessions", form, idempotencyKey);
        return new StripeCheckoutSession(Str(root, "id") ?? "", Str(root, "url"));
    }
}

// Stripe webhook signature (EventUtility.ConstructEvent equivalent):
// Stripe-Signature t=<unix>,v1=<hex HMAC-SHA256(secret, "<t>.<payload>")>,
// 5-minute tolerance, constant-time compare.
public static class StripeWebhookSignature
{
    public static bool Verify(string payload, string? signatureHeader, string secret,
        DateTimeOffset? now = null, int toleranceSeconds = 300)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrEmpty(secret))
            return false;
        string? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in signatureHeader.Split(','))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2) continue;
            if (kv[0].Trim() == "t") timestamp = kv[1].Trim();
            else if (kv[0].Trim() == "v1") signatures.Add(kv[1].Trim());
        }
        if (timestamp == null || signatures.Count == 0
            || !long.TryParse(timestamp, out var ts)) return false;
        var age = Math.Abs((now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() - ts);
        if (age > toleranceSeconds) return false;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var expected = Convert.ToHexString(
            hmac.ComputeHash(Encoding.UTF8.GetBytes(timestamp + "." + payload)))
            .ToLowerInvariant();
        return signatures.Any(sig => TenantFactory.FixedTimeEquals(
            sig.ToLowerInvariant(), expected));
    }
    // Test/helper: build a valid header for a payload+secret.
    public static string Sign(string payload, string secret, long timestamp)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var sig = Convert.ToHexString(
            hmac.ComputeHash(Encoding.UTF8.GetBytes(timestamp + "." + payload)))
            .ToLowerInvariant();
        return $"t={timestamp},v1={sig}";
    }
}
