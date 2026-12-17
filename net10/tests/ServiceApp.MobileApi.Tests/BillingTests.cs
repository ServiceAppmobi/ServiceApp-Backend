using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using ServiceApp.MobileApi;
using Xunit;
namespace ServiceApp.MobileApi.Tests;

// Stage 4C: tenant provision / usage / subscribe-native / checkout /
// Stripe webhook, legacy formats, 402 gate, idempotency.
public class FakeStripe : IStripeClient
{
    public bool IsConfigured { get; set; } = true;
    public int CustomersCreated, SubscriptionsCreated, SessionsCreated, EphemeralKeys, PixCreated;
    public List<string> IdempotencyKeys = new();
    public Dictionary<string, StripeCustomer> Customers = new();
    public Dictionary<string, StripeSubscription> Subscriptions = new();
    public Dictionary<string, StripePaymentIntent> PaymentIntents = new();
    public (string CustomerId, long Amount, IReadOnlyDictionary<string, string> Metadata,
        string PayerName, string? PayerEmail)? LastPix;
    private int _seq;
    public Task<StripeCustomer> GetCustomerAsync(string id) =>
        Customers.TryGetValue(id, out var c) ? Task.FromResult(c)
        : throw new StripeApiException(404, "No such customer.");
    public Task<StripeCustomer> CreateCustomerAsync(string? email, string tenantId, string key)
    {
        IdempotencyKeys.Add(key); CustomersCreated++;
        var c = new StripeCustomer("cus_" + (++_seq), email, false);
        Customers[c.Id] = c; return Task.FromResult(c);
    }
    public Task<List<StripeCustomer>> ListCustomersByEmailAsync(string email, int limit = 10) =>
        Task.FromResult(Customers.Values.Where(c => c.Email == email).Take(limit).ToList());
    public Task<string?> CreateEphemeralKeyAsync(string customerId)
    { EphemeralKeys++; return Task.FromResult<string?>("ek_test_secret"); }
    public Task<StripeSubscription> GetSubscriptionAsync(string id, bool expand = false) =>
        Subscriptions.TryGetValue(id, out var s) ? Task.FromResult(s)
        : throw new StripeApiException(404, "No such subscription.");
    public Task<StripeSubscription> CreateSubscriptionAsync(string customerId, string priceId,
        IReadOnlyDictionary<string, string> metadata, string key)
    {
        IdempotencyKeys.Add(key); SubscriptionsCreated++;
        var s = new StripeSubscription("sub_" + (++_seq), "incomplete", false,
            DateTimeOffset.UtcNow.AddMonths(1).ToUnixTimeSeconds(), customerId,
            "si_" + _seq, priceId, "pi_secret_" + _seq, metadata);
        Subscriptions[s.Id] = s; return Task.FromResult(s);
    }
    public Task<StripeSubscription> UpdateSubscriptionAsync(string id, string? itemId,
        string? priceId, bool? cancelAtPeriodEnd,
        IReadOnlyDictionary<string, string>? metadata, bool expand = false)
    {
        var s = Subscriptions[id];
        s = s with
        {
            PriceId = priceId ?? s.PriceId,
            CancelAtPeriodEnd = cancelAtPeriodEnd ?? s.CancelAtPeriodEnd,
            Metadata = metadata ?? s.Metadata
        };
        Subscriptions[id] = s; return Task.FromResult(s);
    }
    public Task<StripeCheckoutSession> CreateCheckoutSessionAsync(string customerId,
        string priceId, IReadOnlyDictionary<string, string> metadata, string key)
    {
        IdempotencyKeys.Add(key); SessionsCreated++;
        return Task.FromResult(new StripeCheckoutSession("cs_" + (++_seq),
            "https://checkout.stripe.com/pay/cs_" + _seq));
    }
    public Task<StripePaymentIntent> CreatePixPaymentIntentAsync(string customerId,
        long amountMinor, IReadOnlyDictionary<string, string> metadata,
        string payerName, string? payerEmail)
    {
        PixCreated++;
        LastPix = (customerId, amountMinor, metadata, payerName, payerEmail);
        var pi = new StripePaymentIntent("pi_" + (++_seq), "requires_action",
            amountMinor, "brl", metadata, "pix-code-" + _seq,
            "https://example.test/qr.png", 1893456000);
        PaymentIntents[pi.Id] = pi;
        return Task.FromResult(pi);
    }
    public Task<StripePaymentIntent> GetPaymentIntentAsync(string id) =>
        PaymentIntents.TryGetValue(id, out var pi) ? Task.FromResult(pi)
        : throw new StripeApiException(404, "No such payment_intent.");
}

public class Stage4CBillingTests
{
    private static LegacyConfig Cfg(Dictionary<string, string?>? extra = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["Api-Key"] = "app-key",
            ["Stripe_Account"] = "sk_test_fake",
            ["Stripe_Webhook_Secret"] = "whsec_test_fake"
        };
        if (extra != null) foreach (var kv in extra) values[kv.Key] = kv.Value;
        return new LegacyConfig(new ConfigurationBuilder()
            .AddInMemoryCollection(values).Build());
    }
    private static (BillingService Svc, InMemoryTenantRepository Tenants, FakeStripe Stripe)
        Setup(LegacyConfig? cfg = null)
    {
        var tenants = new InMemoryTenantRepository();
        var stripe = new FakeStripe();
        var svc = new BillingService(new PlanCatalog(), tenants, stripe, cfg ?? Cfg());
        return (svc, tenants, stripe);
    }
    private static TenantAuthContext Bearer(string userName, string userId = "guid-1") =>
        new(new[] { userName, userId }, null, true, false);
    private static TenantAuthContext TenantKey(string key) =>
        new(Array.Empty<string>(), key, false, false);
    private static JsonElement Json(object? body) =>
        JsonSerializer.SerializeToElement(body);
    private static async Task<(ReceptionistTenantInfoDto Info, BillingResult Result)>
        Provision(BillingService svc, TenantAuthContext auth, string? userId = null,
            string? country = null)
    {
        var r = await svc.ProvisionAsync(new ReceptionistProvisionRequest(
            userId, null, "Biz", "Owner", "+5511999", "pt", country), auth);
        return ((ReceptionistTenantInfoDto)r.Body!, r);
    }

    [Fact] public void LegacyPlanDtoShapeAndRegions()
    {
        var catalog = new PlanCatalog();
        var br = catalog.PlansForCountry(null); // default BR
        Assert.Equal(3, br.Count);
        Assert.Equal(new[] { "starter", "pro", "business" }, br.Select(p => p.Id).ToArray());
        Assert.Equal(new[] { "starter", "pro", "scale" }, br.Select(p => p.Tier).ToArray());
        Assert.Equal(new[] { 97, 197, 397 }, br.Select(p => p.PriceBrl).ToArray());
        Assert.All(br, p => Assert.Equal("brl", p.Currency));
        Assert.All(br, p => Assert.Equal("month", p.Interval));
        Assert.All(br, p => Assert.Equal("BR", p.Country));
        Assert.Equal(9700L, br[0].AmountMinor);
        Assert.Equal(br[0].StripePriceId, br[0].PriceId);
        Assert.Equal(new[] { "pt" }, br[0].Languages.ToArray());
        var de = catalog.PlansForCountry("DEU");
        Assert.All(de, p => Assert.Equal("EU_WEST", p.Region));
        Assert.All(de, p => Assert.Equal("DE", p.Country));
        Assert.All(de, p => Assert.Equal(0, p.PriceBrl));
        var cl = catalog.PlansForCountry("CL");
        Assert.Equal(24900L, cl[0].AmountMinor); // CLP zero-decimal
        var unknown = catalog.PlansForCountry("ZZ");
        Assert.All(unknown, p => Assert.Equal("WORLD_MID", p.Region));
        Assert.All(unknown, p => Assert.Equal("ZZ", p.Country));
        Assert.Equal("business", catalog.FindPlan("scale", "BR")!.Id);
        Assert.Equal("business", catalog.FindPlan("BUSINESS", "MX")!.Id);
        Assert.Null(catalog.FindPlan("nope", "BR"));
        Assert.Equal(42, new[] { "BR","CA","CL","CO","GB","MX","PE","PL","US","UY",
            "DE","CZ","AR","ZZ" }.Sum(c => catalog.PlansForCountry(c).Count));
    }

    [Fact] public async Task ProvisionIsIdempotentAndLegacyShaped()
    {
        var (svc, tenants, _) = Setup();
        var (info, r1) = await Provision(svc, Bearer("pawel"), userId: "device-123",
            country: "BRA");
        Assert.Equal(200, r1.Status);
        Assert.False(string.IsNullOrEmpty(info.Id));
        Assert.False(string.IsNullOrEmpty(info.ApiKey));
        Assert.Equal("Biz", info.Config!.BusinessName);
        Assert.Equal("", info.Config.GreetingText);
        Assert.Equal("manual", info.Config.Mode);
        Assert.Single(info.Phones!);
        Assert.Equal("phone-primary", info.Phones![0].Id);
        Assert.Equal("active", info.Phones[0].Status);
        var json = Json(info);
        Assert.True(json.TryGetProperty("api_key", out _));
        Assert.True(json.GetProperty("config").TryGetProperty("business_name", out _));
        Assert.True(json.GetProperty("phones")[0].TryGetProperty("phone_number", out _));
        // Canonical owner is the login, not the body device id; repeat = same tenant.
        var (again, _) = await Provision(svc, Bearer("pawel"), userId: "device-123");
        Assert.Equal(info.Id, again.Id);
        Assert.Equal(info.ApiKey, again.ApiKey);
        var tenant = tenants.GetTenant(info.Id)!;
        Assert.Equal("pawel", tenant.OwnerUserId);
        Assert.Equal("BR", tenant.Country);
        Assert.Equal("free", tenant.PlanId);
        Assert.Equal(15, tenant.MinutesLimit);
    }

    [Fact] public async Task ProvisionRecoveryRules()
    {
        var (svc, _, _) = Setup();
        var (info, _) = await Provision(svc, Bearer("pawel"));
        // Shared app key + body user_id alone must not disclose existing tenant.
        var denied = await svc.ProvisionAsync(new ReceptionistProvisionRequest(
            "pawel", null, null, null, null, null, null),
            new TenantAuthContext(Array.Empty<string>(), null, false, true));
        Assert.Equal(401, denied.Status);
        Assert.Equal("tenant_recovery_requires_login",
            Json(denied.Body).GetProperty("error").GetString());
        Assert.Equal("sign_in", Json(denied.Body).GetProperty("action").GetString());
        // Tenant key proves ownership and relinks to the new login.
        var recovered = await svc.ProvisionAsync(new ReceptionistProvisionRequest(
            "pawel", null, null, null, null, null, null),
            new TenantAuthContext(new[] { "pawel2" }, info.ApiKey, true, false));
        Assert.Equal(200, recovered.Status);
        Assert.Equal(info.Id, ((ReceptionistTenantInfoDto)recovered.Body!).Id);
        // No bearer, no app key: creates nothing.
        var (svc2, tenants2, _) = Setup();
        var noAuth = await svc2.ProvisionAsync(new ReceptionistProvisionRequest(
            "someone", null, null, null, null, null, null), TenantAuthContext.Anonymous);
        Assert.Equal(401, noAuth.Status);
        Assert.Equal("unauthorized", Json(noAuth.Body).GetProperty("error").GetString());
        Assert.Null(tenants2.GetTenantByOwner("someone"));
        // Legacy shared-key provision (pre-login installs) still works.
        var legacy = await svc2.ProvisionAsync(new ReceptionistProvisionRequest(
            "device-9", null, null, null, null, null, null),
            new TenantAuthContext(Array.Empty<string>(), null, false, true));
        Assert.Equal(200, legacy.Status);
    }

    [Fact] public async Task UsageAndGate402()
    {
        var (svc, tenants, _) = Setup();
        var (info, _) = await Provision(svc, Bearer("pawel"));
        var usage = svc.GetUsage(info.Id!, TenantKey(info.ApiKey!));
        Assert.Equal(200, usage.Status);
        var dto = (ReceptionistUsageDto)usage.Body!;
        Assert.False(dto.Allowed);
        Assert.Equal("payment_required", dto.Reason);
        Assert.Equal("free", dto.Plan);
        Assert.Equal(15, dto.MinutesLeft);
        var usageJson = Json(dto);
        Assert.True(usageJson.TryGetProperty("minutes_used", out _));
        Assert.True(usageJson.TryGetProperty("paid_until_utc", out _));
        Assert.True(usageJson.TryGetProperty("cancel_at_period_end", out _));
        // Wrong tenant key / app key alone: 401 tenant_unauthorized.
        Assert.Equal(401, svc.GetUsage(info.Id!, TenantKey("wrong")).Status);
        Assert.Equal(401, svc.GetUsage(info.Id!,
            new TenantAuthContext(Array.Empty<string>(), null, false, true)).Status);
        // Bearer owner works without tenant key.
        Assert.Equal(200, svc.GetUsage(info.Id!, Bearer("pawel")).Status);

        // 402 gate: auto/calendar need paid; manual is free.
        var auto = ReceptionistConfig.CreateDefault(); auto.Mode = "auto";
        var gated = await svc.SaveConfigAsync(info.Id!, auto, TenantKey(info.ApiKey!));
        Assert.Equal(402, gated.Status);
        Assert.Equal("payment_required", Json(gated.Body).GetProperty("error").GetString());
        Assert.Equal("free", Json(gated.Body).GetProperty("plan").GetString());
        var manual = ReceptionistConfig.CreateDefault();
        Assert.Equal(200, (await svc.SaveConfigAsync(info.Id!, manual,
            TenantKey(info.ApiKey!))).Status);
        var badMode = ReceptionistConfig.CreateDefault(); badMode.Mode = "turbo";
        Assert.Equal(400, (await svc.SaveConfigAsync(info.Id!, badMode,
            TenantKey(info.ApiKey!))).Status);

        // Paid tenant: allowed + auto saves; exhausted minutes gate again.
        var tenant = tenants.GetTenant(info.Id!)!;
        tenant.PlanId = "pro"; tenant.MinutesLimit = 300; tenant.MinutesUsed = 10;
        tenant.PaidUntilUtc = DateTime.UtcNow.AddMonths(1);
        tenant.SubscriptionStatus = "active";
        var paidUsage = (ReceptionistUsageDto)svc.GetUsage(info.Id!,
            TenantKey(info.ApiKey!)).Body!;
        Assert.True(paidUsage.Allowed); Assert.Null(paidUsage.Reason);
        Assert.Equal(290, paidUsage.MinutesLeft); Assert.True(paidUsage.Upgraded);
        Assert.Equal(200, (await svc.SaveConfigAsync(info.Id!, auto,
            TenantKey(info.ApiKey!))).Status);
        tenant.MinutesUsed = 300;
        var exhausted = (ReceptionistUsageDto)svc.GetUsage(info.Id!,
            TenantKey(info.ApiKey!)).Body!;
        Assert.False(exhausted.Allowed);
        Assert.Equal("minutes_exhausted", exhausted.Reason);
        Assert.Equal(402, (await svc.SaveConfigAsync(info.Id!, auto,
            TenantKey(info.ApiKey!))).Status);
        tenant.MinutesUsed = 0; tenant.PaymentFailed = true;
        Assert.Equal("payment_failed", ((ReceptionistUsageDto)svc.GetUsage(info.Id!,
            TenantKey(info.ApiKey!)).Body!).Reason);
        tenant.PaymentFailed = false; tenant.PaidUntilUtc = DateTime.UtcNow.AddDays(-1);
        Assert.False(svc.HasPaidSubscription(tenant));
    }

    [Fact] public async Task SubscribeNativeCreatesOnceAndReuses()
    {
        var (svc, tenants, stripe) = Setup();
        var (info, _) = await Provision(svc, Bearer("pawel"), country: "BR");
        var req = new ReceptionistCheckoutRequest("pro", "BR", "p@example.com");
        var r1 = await svc.SubscribeNativeAsync(info.Id!, req, TenantKey(info.ApiKey!));
        Assert.Equal(200, r1.Status);
        var j1 = Json(r1.Body);
        Assert.Equal("pro", j1.GetProperty("plan").GetString());
        Assert.Equal("brl", j1.GetProperty("currency").GetString());
        Assert.Equal(197m, j1.GetProperty("amount").GetDecimal());
        Assert.Equal(300, j1.GetProperty("minutes").GetInt32());
        Assert.False(string.IsNullOrEmpty(
            j1.GetProperty("paymentIntentClientSecret").GetString()));
        Assert.False(string.IsNullOrEmpty(
            j1.GetProperty("ephemeralKeySecret").GetString()));
        Assert.Equal(1, stripe.CustomersCreated);
        Assert.Equal(1, stripe.SubscriptionsCreated);
        // Same plan again: no duplicate customer/subscription.
        var r2 = await svc.SubscribeNativeAsync(info.Id!, req, TenantKey(info.ApiKey!));
        Assert.Equal(200, r2.Status);
        Assert.Equal(j1.GetProperty("subscriptionId").GetString(),
            Json(r2.Body).GetProperty("subscriptionId").GetString());
        Assert.Equal(1, stripe.CustomersCreated);
        Assert.Equal(1, stripe.SubscriptionsCreated);
        // Plan change updates the same subscription in place.
        var r3 = await svc.SubscribeNativeAsync(info.Id!,
            new ReceptionistCheckoutRequest("business", "BR", null),
            TenantKey(info.ApiKey!));
        Assert.Equal(200, r3.Status);
        Assert.Equal(1, stripe.SubscriptionsCreated);
        Assert.Equal("business", Json(r3.Body).GetProperty("plan").GetString());
        Assert.Equal(800, Json(r3.Body).GetProperty("minutes").GetInt32());
        // Invalid plan / unauthorized.
        Assert.Equal(400, (await svc.SubscribeNativeAsync(info.Id!,
            new ReceptionistCheckoutRequest("nope", "BR", null),
            TenantKey(info.ApiKey!))).Status);
        Assert.Equal(401, (await svc.SubscribeNativeAsync(info.Id!, req,
            TenantKey("wrong"))).Status);
    }

    [Fact] public async Task CheckoutSessionThenExistingSubscriptionUpdates()
    {
        var (svc, _, stripe) = Setup();
        var (info, _) = await Provision(svc, Bearer("pawel"), country: "MX");
        var r1 = await svc.CreateCheckoutAsync(info.Id!,
            new ReceptionistCheckoutRequest("starter", "MX", null),
            TenantKey(info.ApiKey!));
        Assert.Equal(200, r1.Status);
        Assert.StartsWith("https://checkout.stripe.com/",
            Json(r1.Body).GetProperty("url").GetString());
        Assert.Equal(1, stripe.SessionsCreated);
        // Once a subscription exists, checkout never creates a second one.
        await svc.SubscribeNativeAsync(info.Id!,
            new ReceptionistCheckoutRequest("starter", "MX", null),
            TenantKey(info.ApiKey!));
        var r2 = await svc.CreateCheckoutAsync(info.Id!,
            new ReceptionistCheckoutRequest("pro", "MX", null),
            TenantKey(info.ApiKey!));
        Assert.Equal(200, r2.Status);
        var j2 = Json(r2.Body);
        Assert.True(j2.GetProperty("url").ValueKind == JsonValueKind.Null);
        Assert.True(j2.GetProperty("updated").GetBoolean());
        Assert.Equal("pro", j2.GetProperty("plan").GetString());
        Assert.Equal(1, stripe.SessionsCreated);
        Assert.Equal(1, stripe.SubscriptionsCreated);
    }

    private static string InvoicePaidPayload(string tenantId, string priceId,
        long periodEnd, string subId = "sub_1", string customerId = "cus_1") =>
        JsonSerializer.Serialize(new
        {
            id = "evt_1", type = "invoice.paid",
            data = new { @object = new
            {
                id = "in_1", customer = customerId, subscription = subId,
                currency = "brl", amount_paid = 19700,
                metadata = new { tenant_id = tenantId, country = "BR" },
                lines = new { data = new[]
                {
                    new { price = new { id = priceId },
                          period = new { end = periodEnd } }
                } }
            } }
        });

    [Fact] public async Task WebhookInvoicePaidActivatesAndReplayIsIdempotent()
    {
        var (svc, tenants, _) = Setup();
        var (info, _) = await Provision(svc, Bearer("pawel"), country: "BR");
        var tenant = tenants.GetTenant(info.Id!)!;
        tenant.MinutesUsed = 5;
        var proPrice = new PlanCatalog().FindPlan("pro", "BR")!.StripePriceId;
        var periodEnd = DateTimeOffset.UtcNow.AddMonths(1).ToUnixTimeSeconds();
        var payload = InvoicePaidPayload(info.Id!, proPrice, periodEnd);
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var sig = StripeWebhookSignature.Sign(payload, "whsec_test_fake", ts);

        Assert.Equal(400, (await svc.StripeWebhookAsync(payload, "t=1,v1=bad")).Status);
        Assert.Equal(400, (await svc.StripeWebhookAsync(payload, null)).Status);
        var ok = await svc.StripeWebhookAsync(payload, sig);
        Assert.Equal(200, ok.Status); Assert.Null(ok.Body);
        Assert.Equal("pro", tenant.PlanId);
        Assert.Equal(300, tenant.MinutesLimit);
        Assert.Equal(0, tenant.MinutesUsed); // new period resets
        Assert.Equal("active", tenant.SubscriptionStatus);
        Assert.True(svc.HasPaidSubscription(tenant));

        // Replay same invoice: minutes must not reset again.
        tenant.MinutesUsed = 42;
        Assert.Equal(200, (await svc.StripeWebhookAsync(payload, sig)).Status);
        Assert.Equal(42, tenant.MinutesUsed);
        Assert.Equal("pro", tenant.PlanId);

        // Subscription deleted: back to free/manual, replay-safe.
        var delPayload = JsonSerializer.Serialize(new
        {
            id = "evt_2", type = "customer.subscription.deleted",
            data = new { @object = new
            {
                id = "sub_1", @object = "subscription", customer = "cus_1",
                status = "canceled", cancel_at_period_end = false,
                metadata = new { tenant_id = info.Id }
            } }
        });
        var delSig = StripeWebhookSignature.Sign(delPayload, "whsec_test_fake", ts);
        Assert.Equal(200, (await svc.StripeWebhookAsync(delPayload, delSig)).Status);
        Assert.Equal("free", tenant.PlanId);
        Assert.Equal(15, tenant.MinutesLimit);
        Assert.Null(tenant.PaidUntilUtc);
        Assert.Equal("manual", tenant.Config.Mode);
        Assert.Equal(200, (await svc.StripeWebhookAsync(delPayload, delSig)).Status);
        Assert.Equal("free", tenant.PlanId);
    }

    [Fact] public async Task WebhookPixPaymentIntentAndMissingSecret()
    {
        var (svc, tenants, _) = Setup();
        var (info, _) = await Provision(svc, Bearer("pawel"), country: "BR");
        var tenant = tenants.GetTenant(info.Id!)!;
        var payload = JsonSerializer.Serialize(new
        {
            id = "evt_3", type = "payment_intent.succeeded",
            data = new { @object = new
            {
                id = "pi_1", amount = 9700, currency = "brl",
                metadata = new { tenant_id = info.Id, plan_id = "starter", country = "BR" }
            } }
        });
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var sig = StripeWebhookSignature.Sign(payload, "whsec_test_fake", ts);
        Assert.Equal(200, (await svc.StripeWebhookAsync(payload, sig)).Status);
        Assert.Equal("starter", tenant.PlanId);
        var paidUntil = tenant.PaidUntilUtc;
        tenant.MinutesUsed = 7;
        Assert.Equal(200, (await svc.StripeWebhookAsync(payload, sig)).Status);
        Assert.Equal(paidUntil, tenant.PaidUntilUtc); // no double month
        Assert.Equal(7, tenant.MinutesUsed);

        var (svcNoSecret, _, _) = Setup(Cfg(new() { ["Stripe_Webhook_Secret"] = null }));
        // Env may supply it in some runners; only assert when truly unset.
        if (Cfg(new() { ["Stripe_Webhook_Secret"] = null }).StripeWebhookSecret == null)
        {
            var r = await svcNoSecret.StripeWebhookAsync(payload, sig);
            Assert.Equal(503, r.Status);
            Assert.Equal("webhook_secret_not_configured",
                Json(r.Body).GetProperty("error").GetString());
        }
    }

    [Fact] public void StripeConfigKeyNamesAndPlaceholders()
    {
        var cfg = Cfg(new()
        {
            ["Stripe_Account"] = "__STRIPE_SECRET_KEY__",
            ["Stripe_Secret_Key"] = "sk_from_second_name"
        });
        Assert.Equal("sk_from_second_name", cfg.StripeAccount);
        var cfg2 = Cfg(new()
        {
            ["Stripe_Account"] = "REPLACE_ON_SERVER",
            ["Stripe_Secret_Key"] = null,
            ["StripeSecretKey"] = "sk_third"
        });
        // Only assert when env does not inject a real key between names.
        if (Environment.GetEnvironmentVariable("STRIPE_SECRET_KEY") == null)
            Assert.Equal("sk_third", cfg2.StripeAccount);
    }

    private class CaptureHandler : HttpMessageHandler
    {
        public List<(string Url, string? Auth, string? Idem, string? Version, string Body)>
            Requests = new();
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage req, CancellationToken ct)
        {
            var body = req.Content == null ? "" : await req.Content.ReadAsStringAsync(ct);
            Requests.Add((req.RequestUri!.ToString(),
                req.Headers.Authorization?.ToString(),
                req.Headers.TryGetValues("Idempotency-Key", out var i) ? i.First() : null,
                req.Headers.TryGetValues("Stripe-Version", out var v) ? v.First() : null,
                body));
            var json = req.RequestUri.AbsolutePath.Contains("ephemeral")
                ? "{\"id\":\"ek_1\",\"secret\":\"ek_secret\"}"
                : req.RequestUri.AbsolutePath.Contains("checkout")
                ? "{\"id\":\"cs_1\",\"url\":\"https://checkout.stripe.com/pay/cs_1\"}"
                : "{\"id\":\"sub_1\",\"status\":\"incomplete\",\"cancel_at_period_end\":false,"
                  + "\"customer\":\"cus_1\",\"items\":{\"data\":[{\"id\":\"si_1\","
                  + "\"price\":{\"id\":\"price_x\"}}]},\"latest_invoice\":"
                  + "{\"payment_intent\":{\"client_secret\":\"pi_secret\"}}}";
            return new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    [Fact] public async Task StripeRestFormEncodingAndHeaders()
    {
        var handler = new CaptureHandler();
        var client = new StripeRestClient(new HttpClient(handler), Cfg());
        var metadata = new Dictionary<string, string>
        {
            ["tenant_id"] = "t1", ["plan_id"] = "pro", ["tier"] = "pro",
            ["region"] = "BR", ["country"] = "BR", ["product"] = "ai_receptionist"
        };
        var sub = await client.CreateSubscriptionAsync("cus_1", "price_x", metadata, "idem-1");
        Assert.Equal("sub_1", sub.Id);
        Assert.Equal("pi_secret", sub.PaymentIntentClientSecret);
        var create = handler.Requests[0];
        Assert.Equal("https://api.stripe.com/v1/subscriptions", create.Url);
        Assert.Equal("Bearer sk_test_fake", create.Auth);
        Assert.Equal("idem-1", create.Idem);
        var form = System.Web.HttpUtility.ParseQueryString(create.Body);
        Assert.Equal("cus_1", form["customer"]);
        Assert.Equal("price_x", form["items[0][price]"]);
        Assert.Equal("default_incomplete", form["payment_behavior"]);
        Assert.Equal("on_subscription",
            form["payment_settings[save_default_payment_method]"]);
        Assert.Equal("latest_invoice.payment_intent", form["expand[]"]);
        Assert.Equal("t1", form["metadata[tenant_id]"]);
        Assert.Equal("ai_receptionist", form["metadata[product]"]);

        var ek = await client.CreateEphemeralKeyAsync("cus_1");
        Assert.Equal("ek_secret", ek);
        Assert.Equal("2020-08-27", handler.Requests[1].Version);

        var session = await client.CreateCheckoutSessionAsync("cus_1", "price_x",
            metadata, "idem-2");
        Assert.Equal("cs_1", session.Id);
        var checkoutForm = System.Web.HttpUtility.ParseQueryString(
            handler.Requests[2].Body);
        Assert.Equal("subscription", checkoutForm["mode"]);
        Assert.Equal("serviceapp://billing-success?plan=pro",
            checkoutForm["success_url"]);
        Assert.Equal("serviceapp://receptionist", checkoutForm["cancel_url"]);
        Assert.Equal("price_x", checkoutForm["line_items[0][price]"]);
        Assert.Equal("t1", checkoutForm["subscription_data[metadata][tenant_id]"]);
    }
}
