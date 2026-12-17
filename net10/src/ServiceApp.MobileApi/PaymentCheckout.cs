using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
namespace ServiceApp.MobileApi;
// Stage 5C (part 2): legacy Payment (7, Stripe) and Checkout (5, Braintree)
// controllers, identical routes/JSON/error shapes. Stripe/Braintree via
// REST (no SDK packages), same config key names as legacy: Stripe_Account /
// Stripe_Webhook_Secret (CommonHelper, via LegacyConfig) and
// BraintreeEnvironment/MerchantId/PublicKey/PrivateKey, OpenExchangeRateAppId.
// Secret values only from configuration/environment. See docs/API-CONTRACT.md.

public record StripeProductRow(string Id, bool Active, string? Description, string? UnitLabel);
public record StripePriceRow(string Id, bool Active, string Currency, decimal? UnitAmountDecimal,
    string? ProductId);
public static class PaymentLogic
{
    // Legacy PaymentRepository configured acceptance products (product ids,
    // not secrets). Other countries fall back to product search by
    // description "Acceptance of an Service Request" + unit_label = country.
    private static readonly Dictionary<string, string> AcceptanceProducts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Brazil"] = "prod_ScqCtPDg6FFrTI", ["Brasil"] = "prod_ScqCtPDg6FFrTI",
        ["Mexico"] = "prod_ScqE5gJfA4jF8T", ["México"] = "prod_ScqE5gJfA4jF8T",
        ["Spain"] = "prod_T7srRijislNbJ5", ["España"] = "prod_T7srRijislNbJ5",
        ["Canada"] = "prod_TZHtiV1u77TzmG", ["Canadá"] = "prod_TZHtiV1u77TzmG",
        ["USA"] = "prod_TZI1GDPlO6xpqk", ["United States"] = "prod_TZI1GDPlO6xpqk",
        ["United States of America"] = "prod_TZI1GDPlO6xpqk",
        ["Argentina"] = "prod_Td0ffurGho9GcJ", ["Bolivia"] = "prod_Td0l7ETJp5Xmnd",
        ["Chile"] = "prod_Td0ohpPdvGC0dP", ["Colombia"] = "prod_Td0rGszawYG2Ak",
        ["Colombie"] = "prod_Td0rGszawYG2Ak", ["Ecuador"] = "prod_Td0tbXR2mW1cH1",
        ["Guyana"] = "prod_Td0xSG6MNGpdpS", ["Paraguay"] = "prod_Td11viscGVzs4B",
        ["Peru"] = "prod_Td151XCoOp6j35", ["Perú"] = "prod_Td151XCoOp6j35",
        ["Suriname"] = "prod_Td1AjqUnbAJCrY", ["Uruguay"] = "prod_Td1DBP35O2XMhv",
        ["Venezuela"] = "prod_Td1GOGF0oct5bY",
    };
    public static string? AcceptanceProductId(string? country) =>
        country != null && AcceptanceProducts.TryGetValue(country.Trim(), out var id) ? id : null;
    public static StripeProductRow? FindProduct(IEnumerable<StripeProductRow> products,
        string description, string? country) => products.FirstOrDefault(x => x.Active
        && string.Equals(x.Description, description, StringComparison.OrdinalIgnoreCase)
        && string.Equals(x.UnitLabel, country, StringComparison.OrdinalIgnoreCase));
    public static StripePriceRow? FindPrice(IEnumerable<StripePriceRow> prices, string productId) =>
        prices.FirstOrDefault(p => p.Active && p.ProductId == productId);
    public static readonly string[] ZeroDecimalCurrencies = {
        "BIF","CLP","DJF","GNF","HUF","JPY","KMF","KRW","MGA","PYG","RWF","UGX","VND","VUV",
        "XAF","XOF","XPF" };
    // Legacy GetPriceInfo amount: unit_amount_decimal, /100 unless zero-decimal.
    public static decimal? PriceInfoAmount(StripePriceRow price) =>
        ZeroDecimalCurrencies.Contains(price.Currency.ToUpperInvariant())
            ? price.UnitAmountDecimal : price.UnitAmountDecimal / 100;
    public static string? CurrencySymbol(string isoCurrency) => CultureInfo
        .GetCultures(CultureTypes.AllCultures).Where(c => !c.IsNeutralCulture)
        .Select(c => { try { return new RegionInfo(c.Name); } catch { return null; } })
        .Where(r => r != null && r.ISOCurrencySymbol == isoCurrency)
        .Select(r => r!.CurrencySymbol).FirstOrDefault();
    // Legacy request validation messages (returned as 400 {message}).
    public static string? BeginPaymentError(Guid orderId) =>
        orderId == Guid.Empty ? "OrderId is required." : null;
    public static string? PromotionError(Guid serviceId, string? description,
        double radiusKm, int? maxRecipients) =>
        serviceId == Guid.Empty ? "ServiceId is required."
        : string.IsNullOrWhiteSpace(description) ? "Description is required."
        : description.Length > 1000 ? "Description is too long."
        : radiusKm <= 0 ? "RadiusKilometers must be greater than zero."
        : maxRecipients is <= 0 ? "MaxRecipients must be greater than zero." : null;
    public static JsonObject PaymentIntentResponse(string? clientSecret, string? ephemeralKey,
        string? customerId, decimal? amount, string? currency, string? productId, string? priceId) => new()
    {
        ["clientSecret"] = clientSecret, ["ephemeralKey"] = ephemeralKey,
        ["customerId"] = customerId, ["amount"] = amount, ["currency"] = currency,
        ["productId"] = productId, ["priceId"] = priceId,
    };
}

// Stripe REST for the Payment controller (products/prices/payment intents/
// payment methods). Same parameters legacy Stripe.net calls used.
public class PaymentStripeClient
{
    private readonly Func<HttpClient> _httpFactory;
    private readonly LegacyConfig _cfg;
    private readonly string _baseUrl;
    public PaymentStripeClient(IHttpClientFactory factory, LegacyConfig cfg)
        : this(() => factory.CreateClient("stripe"), cfg, "https://api.stripe.com") { }
    public PaymentStripeClient(HttpClient http, LegacyConfig cfg, string baseUrl = "https://api.stripe.com")
        : this(() => http, cfg, baseUrl) { }
    private PaymentStripeClient(Func<HttpClient> httpFactory, LegacyConfig cfg, string baseUrl)
    { _httpFactory = httpFactory; _cfg = cfg; _baseUrl = baseUrl.TrimEnd('/'); }
    private async Task<JsonElement> SendAsync(HttpMethod method, string path,
        List<KeyValuePair<string, string>>? form = null)
    {
        var key = _cfg.StripeAccount;
        if (string.IsNullOrWhiteSpace(key))
            throw new StripeApiException(0, "Stripe API key is not configured.");
        using var req = new HttpRequestMessage(method, _baseUrl + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        if (form != null) req.Content = new FormUrlEncodedContent(form);
        using var resp = await _httpFactory().SendAsync(req);
        var body = await resp.Content.ReadAsStringAsync();
        JsonElement root;
        try { root = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body).RootElement.Clone(); }
        catch { root = JsonDocument.Parse("{}").RootElement.Clone(); }
        if (!resp.IsSuccessStatusCode)
        {
            var message = root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.Object
                && err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String
                ? m.GetString()! : $"Stripe request failed (HTTP {(int)resp.StatusCode}).";
            throw new StripeApiException((int)resp.StatusCode, message);
        }
        return root;
    }
    private static string? Str(JsonElement e, string n) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v)
        && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static bool Bool(JsonElement e, string n) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v)
        && v.ValueKind == JsonValueKind.True;
    private static IEnumerable<JsonElement> Data(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var d)
        && d.ValueKind == JsonValueKind.Array ? d.EnumerateArray() : Enumerable.Empty<JsonElement>();
    private static StripeProductRow Product(JsonElement e) => new(
        Str(e, "id") ?? "", Bool(e, "active"), Str(e, "description"), Str(e, "unit_label"));
    public async Task<StripeProductRow?> GetProductAsync(string productId) =>
        Product(await SendAsync(HttpMethod.Get, "/v1/products/" + Uri.EscapeDataString(productId)));
    public async Task<List<StripeProductRow>> ListAllProductsAsync()
    {
        var all = new List<StripeProductRow>(); string? after = null;
        while (true)
        {
            var root = await SendAsync(HttpMethod.Get, "/v1/products?limit=100"
                + (after == null ? "" : "&starting_after=" + Uri.EscapeDataString(after)));
            var page = Data(root).Select(Product).ToList();
            if (page.Count == 0) return all;
            all.AddRange(page); after = page[^1].Id;
            if (!Bool(root, "has_more")) return all;
        }
    }
    public async Task<StripePriceRow?> PriceForProductAsync(string productId)
    {
        string? after = null;
        while (true)
        {
            var root = await SendAsync(HttpMethod.Get, "/v1/prices?limit=50&expand[]=data.product"
                + (after == null ? "" : "&starting_after=" + Uri.EscapeDataString(after)));
            var page = Data(root).Select(e => new StripePriceRow(
                Str(e, "id") ?? "", Bool(e, "active"), Str(e, "currency") ?? "",
                e.TryGetProperty("unit_amount_decimal", out var amt)
                    && amt.ValueKind == JsonValueKind.String
                    && decimal.TryParse(amt.GetString(), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var dec) ? dec
                : e.TryGetProperty("unit_amount", out var minor)
                    && minor.ValueKind == JsonValueKind.Number ? minor.GetDecimal() : null,
                e.TryGetProperty("product", out var p)
                    ? p.ValueKind == JsonValueKind.String ? p.GetString() : Str(p, "id") : null)).ToList();
            if (page.Count == 0) return null;
            var found = PaymentLogic.FindPrice(page, productId);
            if (found != null) return found;
            after = page[^1].Id;
            if (!Bool(root, "has_more")) return null;
        }
    }
    public async Task<JsonElement> CreatePaymentIntentAsync(
        List<KeyValuePair<string, string>> form) =>
        await SendAsync(HttpMethod.Post, "/v1/payment_intents", form);
    public async Task<JsonElement> ListPaymentMethodsAsync(string customerId) =>
        await SendAsync(HttpMethod.Get, "/v1/payment_methods?customer="
            + Uri.EscapeDataString(customerId) + "&type=card");
    public async Task<StripeProductRow?> AcceptanceProductAsync(string? country)
    {
        var configuredId = PaymentLogic.AcceptanceProductId(country);
        if (configuredId != null)
        {
            var product = await GetProductAsync(configuredId);
            return product != null && product.Active && string.Equals(product.Description,
                "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase)
                ? product : null;
        }
        return PaymentLogic.FindProduct(await ListAllProductsAsync(),
            "Acceptance of an Service Request", country);
    }
    public async Task<StripeProductRow?> PromotionProductAsync(string? country) =>
        PaymentLogic.FindProduct(await ListAllProductsAsync(), "Service Promotion", country);
}

// Braintree gateway REST (XML), same operations legacy Braintree SDK made:
// client token generate, transaction sale (submit for settlement), search.
public class BraintreeClient
{
    private readonly Func<HttpClient> _httpFactory;
    private readonly string? _environment, _merchantId, _publicKey, _privateKey;
    public BraintreeClient(IHttpClientFactory factory, IConfiguration config)
        : this(() => factory.CreateClient(), config) { }
    public BraintreeClient(HttpClient http, IConfiguration config) : this(() => http, config) { }
    private BraintreeClient(Func<HttpClient> httpFactory, IConfiguration config)
    {
        _httpFactory = httpFactory;
        string? Get(string name) => config[name] ?? Environment.GetEnvironmentVariable(name);
        _environment = Get("BraintreeEnvironment"); _merchantId = Get("BraintreeMerchantId");
        _publicKey = Get("BraintreePublicKey"); _privateKey = Get("BraintreePrivateKey");
    }
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_merchantId)
        && !string.IsNullOrWhiteSpace(_publicKey) && !string.IsNullOrWhiteSpace(_privateKey);
    private string Host => string.Equals(_environment, "production", StringComparison.OrdinalIgnoreCase)
        ? "https://api.braintreegateway.com" : "https://api.sandbox.braintreegateway.com";
    private async Task<(int Status, string Body)> SendAsync(string path, string xml)
    {
        if (!IsConfigured) throw new InvalidOperationException("Braintree is not configured.");
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"{Host}/merchants/{Uri.EscapeDataString(_merchantId!)}{path}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_publicKey}:{_privateKey}")));
        req.Headers.TryAddWithoutValidation("Braintree-Version", "2016-10-07");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
        req.Content = new StringContent(xml, Encoding.UTF8, "application/xml");
        using var resp = await _httpFactory().SendAsync(req);
        return ((int)resp.StatusCode, await resp.Content.ReadAsStringAsync());
    }
    public static string ClientTokenXml(string? customerId) => string.IsNullOrWhiteSpace(customerId)
        ? "<client-token></client-token>"
        : $"<client-token><customer-id>{Escape(customerId)}</customer-id></client-token>";
    public static string? ParseClientToken(string xml)
    {
        try { return XDocument.Parse(xml).Root?.Element("value")?.Value; } catch { return null; }
    }
    public async Task<string?> GenerateClientTokenAsync(string? customerId)
    {
        var (_, body) = await SendAsync("/client_token", ClientTokenXml(customerId));
        return ParseClientToken(body);
    }
    public static string SaleXml(decimal amount, string? nonce) =>
        "<transaction><amount>" + amount.ToString("0.00", CultureInfo.InvariantCulture)
        + "</amount><payment-method-nonce>" + Escape(nonce ?? "")
        + "</payment-method-nonce><options><submit-for-settlement>true</submit-for-settlement>"
        + "</options></transaction>";
    public record SaleResult(string? TransactionId, string? Status, List<(string Code, string Message)> Errors);
    public static SaleResult ParseSale(string xml)
    {
        var errors = new List<(string, string)>();
        try
        {
            var root = XDocument.Parse(xml).Root;
            if (root == null) return new(null, null, errors);
            var tx = root.Name.LocalName == "transaction" ? root : root.Element("transaction");
            foreach (var e in root.Descendants("error"))
                errors.Add((e.Element("code")?.Value ?? "", e.Element("message")?.Value ?? ""));
            return new(tx?.Element("id")?.Value,
                tx?.Element("status")?.Value is string s ? PascalStatus(s) : null, errors);
        }
        catch { return new(null, null, errors); }
    }
    // Legacy Braintree TransactionStatus enum ToString (e.g. SubmittedForSettlement).
    public static string PascalStatus(string snake) => string.Concat(snake.Split('_')
        .Select(p => p.Length == 0 ? "" : char.ToUpperInvariant(p[0]) + p[1..]));
    public async Task<SaleResult> SaleAsync(decimal amount, string? nonce)
    {
        var (_, body) = await SendAsync("/transactions", SaleXml(amount, nonce));
        return ParseSale(body);
    }
    public static string SearchXml(string customerId) =>
        "<search><customer-id><is>" + Escape(customerId) + "</is></customer-id></search>";
    public static JsonArray ParseTransactions(string xml)
    {
        var result = new JsonArray();
        try
        {
            foreach (var tx in XDocument.Parse(xml).Descendants("transaction"))
                result.Add(new JsonObject
                {
                    ["id"] = tx.Element("id")?.Value,
                    ["status"] = tx.Element("status")?.Value is string s ? PascalStatus(s) : null,
                    ["amount"] = decimal.TryParse(tx.Element("amount")?.Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out var amt) ? amt : null,
                    ["currencyIsoCode"] = tx.Element("currency-iso-code")?.Value,
                    ["createdAt"] = tx.Element("created-at")?.Value,
                    ["customerId"] = tx.Element("customer")?.Element("id")?.Value,
                });
        }
        catch { /* empty list, as legacy search failure shape is unknown */ }
        return result;
    }
    public async Task<JsonArray> SearchByCustomerAsync(string customerId)
    {
        var (_, body) = await SendAsync("/transactions/advanced_search", SearchXml(customerId));
        return ParseTransactions(body);
    }
    private static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;")
        .Replace(">", "&gt;").Replace("\"", "&quot;");
}

public static class PaymentCheckoutEndpoints
{
    private static async Task<(CommunityFinanceEndpoints.Caller?, IResult?)> AuthorizeAsync(
        HttpRequest req, LegacyConfig cfg, TokenService tokens,
        IUserDetailsRepository details, bool providerOnly = false,
        ICommunityFinanceRepository? repo = null)
    {
        var (caller, err) = await CommunityFinanceEndpoints.AuthorizeAsync(
            req, cfg, tokens, details, providerOnly: false);
        if (err != null || !providerOnly) return (caller, err);
        // Token account type is often empty (stage-3 SQL gap); CRM fallback.
        if (caller!.Claims.AccountTypeId == MarketplaceUtil.ServiceProviderAccountType.ToString()
            || (repo != null && await repo.IsServiceProviderAsync(caller.CrmId)))
            return (caller, null);
        return (null, ApiError.TokenUnauthorized());
    }
    // Legacy actions without [ApiAuthorize] still used LoggedUserDetails(UserId):
    // no/invalid Bearer -> user details null -> 400 code 515 (not 401).
    private static async Task<(CommunityFinanceEndpoints.Caller?, IResult?)> OptionalAuthorizeAsync(
        HttpRequest req, LegacyConfig cfg, TokenService tokens, IUserDetailsRepository details)
    {
        if (!Auth.HasAppKey(req, cfg)) return (null, ApiError.ApiKeyUnauthorized());
        var claims = tokens.Validate(Auth.Bearer(req));
        if (claims == null) return (null, CommunityFinanceEndpoints.Err("515"));
        var row = await details.ByUserIdAsync(claims.UserId);
        if (row == null || !Guid.TryParse(row.UserIdCrm, out var crmId))
            return (null, CommunityFinanceEndpoints.Err("515"));
        return (new CommunityFinanceEndpoints.Caller(claims, row, crmId), null);
    }
    private static List<KeyValuePair<string, string>> Form(params (string, string?)[] fields) =>
        fields.Where(f => f.Item2 != null)
            .Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2!)).ToList();

    public static void MapPaymentCheckout(this WebApplication app)
    {
        var cfg = app.Services.GetRequiredService<LegacyConfig>();
        var repo = CommunityFinanceShared.Repo ?? (cfg.HasDynamics
            ? new DataverseCommunityFinanceRepository(
                app.Services.GetRequiredService<DataverseClientFactory>())
            : new InMemoryCommunityFinanceRepository());
        var details = CommunityFinanceShared.Details ?? new SqlUserDetailsRepository(
            app.Services.GetRequiredService<SqlConnectionFactory>(),
            app.Services.GetRequiredService<IMobileAccountRepository>());
        var stripe = new PaymentStripeClient(
            app.Services.GetRequiredService<IHttpClientFactory>(), cfg);
        var braintree = new BraintreeClient(
            app.Services.GetRequiredService<IHttpClientFactory>(),
            app.Services.GetRequiredService<IConfiguration>());
        MapPayment(app, repo, details, stripe);
        MapCheckout(app, repo, details, braintree);
    }

    private static void MapPayment(WebApplication app, ICommunityFinanceRepository repo,
        IUserDetailsRepository details, PaymentStripeClient stripe)
    {
        async Task<IResult> CreatePaymentIntent(HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IStripeClient ephemeral)
        {
            var body = await CommunityFinanceEndpoints.BodyAsync(req);
            var orderId = body == null ? Guid.Empty
                : JsonIn.GuidProp(body.Value, "orderId") ?? Guid.Empty;
            if (PaymentLogic.BeginPaymentError(orderId) is string validation)
                return ApiError.PlainBad(validation);
            var (caller, err) = await OptionalAuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            try
            {
                var ephemeralKey = await ephemeral.CreateEphemeralKeyAsync(
                    caller!.Details.StripeCustomerId ?? "");
                var country = await repo.OrderCountryNameAsync(caller.CrmId, orderId);
                if (country == null)
                    return ApiError.PlainBad("The order or its country could not be found.");
                var product = await stripe.AcceptanceProductAsync(country);
                if (product == null)
                    return ApiError.PlainBad(
                        "No Stripe acceptance product is configured for the order country.");
                var price = await stripe.PriceForProductAsync(product.Id);
                if (price == null) return ApiError.PlainBad("Unable to create payment intent.");
                var currency = price.Currency.ToUpperInvariant();
                var intent = await stripe.CreatePaymentIntentAsync(Form(
                    ("customer", caller.Details.StripeCustomerId),
                    ("amount", ((long?)price.UnitAmountDecimal)?.ToString(CultureInfo.InvariantCulture)),
                    ("currency", currency), ("payment_method_types[0]", "card"),
                    ("metadata[order_id]", orderId.ToString()),
                    ("metadata[country]", country),
                    ("metadata[purpose]", "service_request_acceptance")));
                return Results.Json(PaymentLogic.PaymentIntentResponse(
                    intent.TryGetProperty("client_secret", out var secret)
                        ? secret.GetString() : null,
                    ephemeralKey, caller.Details.StripeCustomerId,
                    price.UnitAmountDecimal, currency, product.Id, price.Id));
            }
            catch (StripeApiException ex) { return ApiError.PlainBad(ex.Message); }
        }
        app.MapPost("/api/Payment/create-payment-intent", CreatePaymentIntent);
        app.MapPost("/api/Payment/CreatePaymentIntent", CreatePaymentIntent);

        async Task<IResult> UsePaymentIntent(string paymentIntentId, HttpRequest req,
            LegacyConfig cfg, TokenService tokens)
        {
            var (caller, err) = await OptionalAuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            IResult ErrorPayment(string message) => Results.Json(new JsonObject
                { ["isAcceptPayment"] = false, ["message"] = message });
            try
            {
                var country = await repo.ContactCountryNameAsync(caller!.CrmId);
                var product = await stripe.AcceptanceProductAsync(country);
                if (product == null)
                    return ErrorPayment(
                        "No Stripe acceptance product is configured for the user country.");
                var price = await stripe.PriceForProductAsync(product.Id);
                if (price == null) return ErrorPayment("Unable to create payment intent.");
                var intent = await stripe.CreatePaymentIntentAsync(Form(
                    ("customer", caller.Details.StripeCustomerId),
                    ("amount", ((long?)price.UnitAmountDecimal)?.ToString(CultureInfo.InvariantCulture)),
                    ("currency", price.Currency.ToUpperInvariant()),
                    ("payment_method", paymentIntentId),
                    ("confirm", "true"), ("off_session", "true")));
                // Legacy returned the Stripe PaymentIntent object; raw Stripe
                // JSON is the closest identical shape.
                return Results.Json(JsonNode.Parse(intent.GetRawText()));
            }
            catch (StripeApiException ex) { return ErrorPayment(ex.Message); }
        }
        app.MapPost("/api/Payment/use-payment-intent/{paymentIntentId}", UsePaymentIntent);
        app.MapPost("/api/Payment/UsePaymentIntent/{paymentIntentId}", UsePaymentIntent);

        async Task<IResult> CreatePromotion(HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IStripeClient ephemeral, IMarketplaceRepository market)
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details,
                providerOnly: true, repo: repo);
            if (err != null) return err;
            var body = await CommunityFinanceEndpoints.BodyAsync(req);
            var serviceId = body == null ? Guid.Empty
                : JsonIn.GuidProp(body.Value, "serviceId") ?? Guid.Empty;
            var description = body == null ? null : JsonIn.S(body.Value, "description");
            var radius = body == null ? 0 : JsonIn.D(body.Value, "radiusKilometers") ?? 0;
            var maxRecipients = body == null ? null : JsonIn.I(body.Value, "maxRecipients");
            if (PaymentLogic.PromotionError(serviceId, description, radius, maxRecipients)
                    is string validation)
                return ApiError.PlainBad(validation);
            try
            {
                var ephemeralKey = await ephemeral.CreateEphemeralKeyAsync(
                    caller!.Details.StripeCustomerId ?? "");
                var country = await repo.ContactCountryNameAsync(caller.CrmId);
                var product = await stripe.PromotionProductAsync(country);
                if (product == null)
                    return ApiError.PlainBad(
                        "No Stripe service promotion product is configured for the provider country.");
                var price = await stripe.PriceForProductAsync(product.Id);
                if (price == null)
                    return ApiError.PlainBad("Unable to create promotion payment intent.");
                var currency = price.Currency.ToUpperInvariant();
                var validUntil = DateTime.UtcNow.AddDays(5); // PromotionValidityDays
                var form = Form(
                    ("customer", caller.Details.StripeCustomerId),
                    ("amount", ((long?)price.UnitAmountDecimal)?.ToString(CultureInfo.InvariantCulture)),
                    ("currency", currency), ("payment_method_types[0]", "card"),
                    ("metadata[purpose]", "service_promotion"),
                    ("metadata[provider_id]", caller.CrmId.ToString()),
                    ("metadata[service_id]", serviceId.ToString()),
                    ("metadata[description]", description!.Length > 500
                        ? description[..500] : description),
                    ("metadata[radius_km]", radius.ToString(CultureInfo.InvariantCulture)),
                    ("metadata[valid_until]", validUntil.ToString("O", CultureInfo.InvariantCulture)),
                    ("metadata[max_recipients]", maxRecipients?.ToString(CultureInfo.InvariantCulture)));
                var intent = await stripe.CreatePaymentIntentAsync(form);
                var recipients = await market.PromotionRecipientsAsync(caller.CrmId, radius, maxRecipients);
                return Results.Json(new JsonObject
                {
                    ["response"] = PaymentLogic.PaymentIntentResponse(
                        intent.TryGetProperty("client_secret", out var secret)
                            ? secret.GetString() : null,
                        ephemeralKey, caller.Details.StripeCustomerId,
                        price.UnitAmountDecimal, currency, product.Id, price.Id),
                    ["recipientsCount"] = recipients.Count,
                    ["validUntil"] = LegacyMap.Date(validUntil),
                });
            }
            catch (StripeApiException ex) { return ApiError.PlainBad(ex.Message); }
        }
        app.MapPost("/api/Payment/create-promotion-payment-intent", CreatePromotion);
        app.MapPost("/api/Payment/CreatePromotionPaymentIntent", CreatePromotion);

        // [AllowAnonymous] webhook: signature only, no Api-Key/Bearer (Stripe
        // cannot send them). Bad signature -> 400 {message}, as legacy.
        async Task<IResult> Webhook(HttpRequest req, LegacyConfig cfg,
            IMarketplaceRepository market)
        {
            var payload = await new StreamReader(req.Body).ReadToEndAsync();
            var secret = cfg.StripeWebhookSecret;
            if (string.IsNullOrWhiteSpace(secret)
                || !StripeWebhookSignature.Verify(payload,
                    req.Headers["Stripe-Signature"].FirstOrDefault(), secret))
                return ApiError.PlainBad("Invalid Stripe webhook signature.");
            try
            {
                using var doc = JsonDocument.Parse(payload);
                var root = doc.RootElement;
                if (root.TryGetProperty("type", out var type)
                    && type.GetString() == "payment_intent.succeeded"
                    && root.TryGetProperty("data", out var data)
                    && data.TryGetProperty("object", out var obj)
                    && obj.TryGetProperty("metadata", out var meta)
                    && meta.ValueKind == JsonValueKind.Object
                    && meta.TryGetProperty("purpose", out var purpose)
                    && purpose.GetString() == "service_promotion")
                {
                    // Legacy recomputed recipients and sent the
                    // "ServicePromotion" push. Push sending is not ported yet
                    // (stage 4A gap); recipients/devices are resolved so the
                    // flow is ready, but nothing is sent. See API-CONTRACT.
                    var providerId = Guid.Parse(meta.GetProperty("provider_id").GetString()!);
                    var radius = double.Parse(meta.GetProperty("radius_km").GetString()!,
                        NumberStyles.Float, CultureInfo.InvariantCulture);
                    int? max = meta.TryGetProperty("max_recipients", out var mr)
                        && int.TryParse(mr.GetString(), out var parsed) ? parsed : null;
                    var recipients = await market.PromotionRecipientsAsync(providerId, radius, max);
                    foreach (var recipient in recipients)
                        if (Guid.TryParse(recipient["id"]?.GetValue<string>(), out var id))
                            _ = await market.DevicesForUserAsync(id);
                }
            }
            catch (Exception ex) when (ex is JsonException or FormatException
                or KeyNotFoundException or InvalidOperationException)
            { return ApiError.PlainBad(ex.Message); }
            return Results.StatusCode(200);
        }
        app.MapPost("/api/Payment/webhook", Webhook);
        app.MapPost("/api/Payment/StripeWebhook", Webhook);

        async Task<IResult> ListPaymentMethods(HttpRequest req, LegacyConfig cfg,
            TokenService tokens)
        {
            var (caller, err) = await OptionalAuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            if (string.IsNullOrWhiteSpace(caller!.Details.StripeCustomerId))
                return CommunityFinanceEndpoints.Err("518");
            try
            {
                var list = await stripe.ListPaymentMethodsAsync(caller.Details.StripeCustomerId);
                return Results.Json(JsonNode.Parse(list.GetRawText()));
            }
            catch (StripeApiException ex) { return ApiError.PlainBad(ex.Message); }
        }
        app.MapGet("/api/Payment/list-payment-methods", ListPaymentMethods);
        app.MapGet("/api/Payment/GetListPaymentMethods", ListPaymentMethods);

        async Task<IResult> PriceInfo(HttpRequest req, LegacyConfig cfg, TokenService tokens)
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            try
            {
                var country = await repo.ContactCountryNameAsync(caller!.CrmId);
                var products = await stripe.ListAllProductsAsync();
                var product = PaymentLogic.FindProduct(products,
                    "Acceptance of an Service Request", country);
                var price = product == null ? null : await stripe.PriceForProductAsync(product.Id);
                if (product == null || price == null)
                    return CommunityFinanceEndpoints.Err("560");
                string? brand = null, last4 = null;
                if (!string.IsNullOrWhiteSpace(caller.Details.StripeCustomerId))
                {
                    var methods = await stripe.ListPaymentMethodsAsync(caller.Details.StripeCustomerId);
                    if (methods.TryGetProperty("data", out var data)
                        && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0
                        && data[0].TryGetProperty("card", out var card))
                    {
                        brand = card.TryGetProperty("brand", out var b) ? b.GetString() : null;
                        last4 = card.TryGetProperty("last4", out var l) ? l.GetString() : null;
                    }
                }
                var currency = price.Currency.ToUpperInvariant();
                // Legacy StripePriceInfo camelCase order.
                return Results.Json(new JsonObject
                {
                    ["currency"] = PaymentLogic.CurrencySymbol(currency),
                    ["amount"] = PaymentLogic.PriceInfoAmount(price),
                    ["productId"] = product.Id, ["priceId"] = price.Id,
                    ["last4"] = last4, ["brand"] = brand,
                });
            }
            catch (StripeApiException ex) { return ApiError.PlainBad(ex.Message); }
        }
        app.MapGet("/api/Payment/info-credit-card", PriceInfo);
        app.MapGet("/api/Payment/GetPriceInfo", PriceInfo);

        // Legacy stub: provider-only, returns Ok() and does nothing.
        app.MapPost("/api/Payment/BeginPayment", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, details,
                providerOnly: true, repo: repo);
            return err ?? Results.StatusCode(200);
        });
    }

    private static void MapCheckout(WebApplication app, ICommunityFinanceRepository repo,
        IUserDetailsRepository details, BraintreeClient braintree)
    {
        // GetClientToken() has no [ApiAuthorize] (Api-Key only);
        // GetClientToken(customerId) does. Any gateway failure -> Ok("").
        app.MapGet("/api/Checkout/GetClientToken", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) =>
        {
            var customerId = req.Query["customerId"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(customerId))
            {
                if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            }
            else
            {
                var (_, err) = await AuthorizeAsync(req, cfg, tokens, details);
                if (err != null) return err;
            }
            try
            {
                var token = await braintree.GenerateClientTokenAsync(customerId);
                return token == null ? Results.Json("")
                    : Results.Json(new JsonObject { ["token"] = token });
            }
            catch { return Results.Json(""); }
        });
        app.MapPost("/api/Checkout/Checkout", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMarketplaceRepository market, IConfiguration config,
            IHttpClientFactory httpFactory) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            var body = await CommunityFinanceEndpoints.BodyAsync(req);
            var amount = body == null ? 0m : (decimal)(JsonIn.D(body.Value, "amount") ?? 0);
            var currency = body == null ? null : JsonIn.S(body.Value, "currency");
            var nonce = body == null ? null : JsonIn.S(body.Value, "nonce");
            var orderId = body == null ? Guid.Empty
                : JsonIn.GuidProp(body.Value, "orderId") ?? Guid.Empty;
            var rate = await ExchangeRateEurAsync(httpFactory, config, currency);
            if (rate == null) return Results.Json("Can't convert currency", statusCode: 400);
            var eurAmount = amount / 100 * (decimal)rate.Value;
            BraintreeClient.SaleResult sale;
            try { sale = await braintree.SaleAsync(eurAmount, nonce); }
            catch (Exception ex) { return Results.Json(ex.Message, statusCode: 400); }
            if (sale.TransactionId != null)
            {
                var order = await market.ProviderOrderDetailsAsync(caller!.CrmId, orderId,
                    "pending", MarketplaceUtil.CultureOf(req));
                if (order?.CustomerId != null)
                    await repo.CreateInvoiceAsync(caller.CrmId, eurAmount, currency, orderId);
                return Results.Json(new JsonObject
                {
                    ["transactionId"] = sale.TransactionId, ["status"] = sale.Status,
                });
            }
            var errors = string.Concat(sale.Errors.Select(e => $"Error: {e.Code} - {e.Message}\n"));
            return Results.Json(errors, statusCode: 400);
        });
        // No [ApiAuthorize] in legacy (Api-Key only); uses LoggedUserDetails.
        // Legacy passed the SQL user id as the CRM contact id (always failed);
        // the CRM id is used here so the invoice can actually be created.
        app.MapPost("/api/Checkout/CreateInvoice", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMarketplaceRepository market) =>
        {
            var (caller, err) = await OptionalAuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            var body = await CommunityFinanceEndpoints.BodyAsync(req);
            var currency = body == null ? null : JsonIn.S(body.Value, "currency");
            var orderId = body == null ? Guid.Empty
                : JsonIn.GuidProp(body.Value, "orderId") ?? Guid.Empty;
            var order = await market.ProviderOrderDetailsAsync(caller!.CrmId, orderId,
                "pending", MarketplaceUtil.CultureOf(req));
            if (order?.CustomerId != null)
                await repo.CreateInvoiceAsync(caller.CrmId, 100m, currency, orderId);
            return Results.StatusCode(200);
        });
        app.MapGet("/api/Checkout/GetBraintreeTransactionHistory", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            var customerId = req.Query["customerId"].FirstOrDefault() ?? "";
            try { return Results.Json(await braintree.SearchByCustomerAsync(customerId)); }
            catch { return Results.Json(new JsonArray()); }
        });
    }
    // Legacy GetExchangeRate: openexchangerates latest, base=currency,
    // amount EUR = Amount/100 * Rates["EUR"]. Null on any failure/error.
    internal static async Task<double?> ExchangeRateEurAsync(IHttpClientFactory httpFactory,
        IConfiguration config, string? currency)
    {
        var appId = Environment.GetEnvironmentVariable("OpenExchangeRateAppId")
            ?? config["OpenExchangeRateAppId"];
        if (string.IsNullOrWhiteSpace(currency) || string.IsNullOrWhiteSpace(appId)) return null;
        try
        {
            var url = "https://openexchangerates.org/api/latest.json?base="
                + Uri.EscapeDataString(currency) + "&app_id=" + Uri.EscapeDataString(appId);
            var json = await httpFactory.CreateClient().GetStringAsync(url);
            return ParseExchangeRateEur(json);
        }
        catch { return null; }
    }
    public static double? ParseExchangeRateEur(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.True) return null;
            if (root.TryGetProperty("rates", out var rates)
                && rates.TryGetProperty("EUR", out var eur)
                && eur.ValueKind == JsonValueKind.Number) return eur.GetDouble();
            return null;
        }
        catch { return null; }
    }
}
