using System.Text.Json;
using ServiceApp.MobileApi;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<LegacyConfig>();
builder.Services.AddSingleton<PlanCatalog>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<SqlConnectionFactory>();
builder.Services.AddSingleton<ISqlConnectionFactory>(sp => sp.GetRequiredService<SqlConnectionFactory>());
builder.Services.AddSingleton<DataverseClientFactory>();
builder.Services.AddSingleton<IDataverseClientFactory>(sp => sp.GetRequiredService<DataverseClientFactory>());
builder.Services.AddSingleton<IDataverseRepository, DataverseRepository>();
builder.Services.AddHttpClient<SocialAuth>();
builder.Services.AddHttpClient<MarketplaceGoogle>();
// Stage 5A push sending (legacy PushNotificationAdapter config keys).
builder.Services.AddHttpClient<PushNotificationSender>();
builder.Services.AddSingleton<IPushSender>(sp =>
    sp.GetRequiredService<PushNotificationSender>());
// Marketplace core (stage 4A): Dataverse when MicrosoftDynamicsCRM configured.
builder.Services.AddSingleton<IMarketplaceRepository>(sp =>
    sp.GetRequiredService<LegacyConfig>().HasDynamics
        ? new DataverseMarketplaceRepository(sp.GetRequiredService<DataverseClientFactory>())
        : new InMemoryMarketplaceRepository());
// Real SQL when DefaultConnection configured (production), in-memory only dev/test.
builder.Services.AddSingleton<IMobileAccountRepository>(sp =>
    sp.GetRequiredService<LegacyConfig>().HasSql
        ? new SqlAccountRepository(sp.GetRequiredService<SqlConnectionFactory>())
        : new InMemoryAccountRepository());
builder.Services.AddSingleton<ITenantRepository>(sp =>
    sp.GetRequiredService<LegacyConfig>().HasSql
        ? new SqlTenantRepository(sp.GetRequiredService<SqlConnectionFactory>(),
            sp.GetRequiredService<LegacyConfig>())
        : new InMemoryTenantRepository(
            sp.GetRequiredService<LegacyConfig>().DefaultTwilioNumber));
builder.Services.AddHttpClient("stripe");
builder.Services.AddSingleton<IStripeClient>(sp => new StripeRestClient(
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<LegacyConfig>()));
builder.Services.AddSingleton<BillingService>();
// Stage 5B Receptionist calls/bookings/voices/live-token/Twilio.
builder.Services.AddHttpClient("gemini", c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHttpClient("twilio", c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<IReceptionistActivityRepository>(sp =>
    sp.GetRequiredService<LegacyConfig>().HasSql
        ? new SqlReceptionistActivityRepository(
            sp.GetRequiredService<LegacyConfig>(),
            sp.GetRequiredService<ITenantRepository>())
        : new InMemoryReceptionistActivityRepository(
            sp.GetRequiredService<ITenantRepository>(),
            sp.GetRequiredService<ITenantRepository>() is InMemoryTenantRepository mem
                ? mem.AllTenants : null));
builder.Services.AddSingleton<IGeminiLiveClient>(sp => new GeminiLiveClient(
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<LegacyConfig>()));
builder.Services.AddSingleton<ReceptionistVoiceService>();
var app = builder.Build();

// Legacy: GET /api/Account/healthCheck -> 200 "Hello from the other side!"
app.MapGet("/api/Account/healthCheck", (HttpRequest req, LegacyConfig cfg) =>
    Auth.HasAppKey(req, cfg) ? Results.Ok("Hello from the other side!") : ApiError.ApiKeyUnauthorized());
app.MapGet("/health", (LegacyConfig cfg) => Results.Ok(new { status = "ok", config = cfg.Presence() }));

// Legacy ReceptionistController.ListPlans: full plan DTOs, default BR.
app.MapGet("/api/billing/plans", (string? country, PlanCatalog catalog) =>
    Results.Ok(catalog.PlansForCountry(country)));

// ---- Auth/account: identical legacy contract (see docs/API-CONTRACT.md) ----
app.MapPost("/api/Account/Token", async (HttpRequest req, LegacyConfig cfg,
    IMobileAccountRepository accounts, TokenService tokens) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    JsonElement? body = null;
    try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); } catch { }
    if (body == null || body.Value.ValueKind != JsonValueKind.Object) return ApiError.Bad("502", "Invalid request.");
    string? Get(string n) => body.Value.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    var email = Get("email"); var userName = Get("userName"); var password = Get("password");
    if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(userName)) return ApiError.Bad("274", "Email or user name is required.");
    if (string.IsNullOrWhiteSpace(password)) return ApiError.Bad("275", "Password is required.");
    var user = !string.IsNullOrWhiteSpace(email)
        ? await accounts.FindByEmailAsync(email!) : await accounts.FindByUserNameAsync(userName!);
    if (user == null) return ApiError.Bad("214", "User not found.");
    if (!await accounts.CheckPasswordAsync(user, password!)) return ApiError.Bad("107", "Invalid user name or password.");
    return Results.Json(tokens.Response(user.UserId, user.UserName, user.AccountTypeId));
});
// Legacy OWIN endpoint: form-urlencoded, no Api-Key check.
app.MapPost("/Token", async (HttpRequest req, IMobileAccountRepository accounts, TokenService tokens) =>
{
    var form = await req.ReadFormAsync();
    var userName = form["username"].FirstOrDefault(); var password = form["password"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        return Results.Json(new { error = "107" }, statusCode: 400);
    var user = await accounts.FindByUserNameAsync(userName!);
    if (user == null || !await accounts.CheckPasswordAsync(user, password!))
        return Results.Json(new { error = "107" }, statusCode: 400);
    var r = tokens.Response(user.UserId, user.UserName, user.AccountTypeId);
    r["expires_in"] = 1036800; // numeric on raw OWIN shape, string via /api/Account/Token
    return Results.Json(r);
});
// Social login: raw JSON string body, no auto-registration (legacy).
foreach (var (path, code, kind) in new[]{("/api/Account/AppleLogin","608","apple"),("/api/Account/GoogleLogin","510","google"),("/api/Account/FacebookLogin","610","facebook")})
    app.MapPost(path, async (HttpRequest req, LegacyConfig cfg, SocialAuth social, IMobileAccountRepository accounts, TokenService tokens) =>
    {
        if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
        var raw = (await new StreamReader(req.Body).ReadToEndAsync()).Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(raw)) return Results.BadRequest();
        var profile = kind switch { "apple" => await social.AppleAsync(raw),
            "google" => await social.GoogleAsync(raw), _ => await social.FacebookAsync(raw) };
        if (profile == null) return ApiError.Bad(code, "Invalid token.");
        var user = await accounts.FindByEmailAsync(profile.Email);
        if (user == null) return ApiError.Bad("214", "User not found.");
        return Results.Json(tokens.Response(user.UserId, user.UserName, user.AccountTypeId,
            profile.FirstName, profile.LastName, profile.Email, profile.Picture, profile.Locale));
    });
// Registration (legacy RegisterController): customer + login-exists + SQL-only.
app.MapPost("/api/Register/GetLoginExists", async (HttpRequest req, LegacyConfig cfg, IMobileAccountRepository accounts) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    JsonElement body; try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
    catch { return ApiError.Bad("502", "Invalid request."); }
    var r = RegisterRequest.Parse(body);
    if (string.IsNullOrEmpty(r.Login)) return ApiError.Bad("108", "Login is required.");
    if (await accounts.FindByUserNameAsync(r.Login) != null) return ApiError.Bad("036", "Login exists.");
    if (!string.IsNullOrEmpty(r.Email) && await accounts.EmailExistsAsync(r.Email)) return ApiError.Bad("269", "Email exists.");
    return Results.NoContent();
});
app.MapPost("/api/Register/RegisterCustomer", async (HttpRequest req, LegacyConfig cfg,
    IMobileAccountRepository accounts, IDataverseRepository crm, TokenService tokens) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    JsonElement body; try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
    catch { return ApiError.Bad("502", "Invalid request."); }
    var r = RegisterRequest.Parse(body);
    if (r.Validate() is string err) return ApiError.Bad(err, "Validation failed.");
    if (await accounts.EmailExistsAsync(r.Email!)) return ApiError.Bad("269", "Email exists.");
    if (await accounts.FindByUserNameAsync(r.Login!) != null) return ApiError.Bad("031", "User exists.");
    if (!cfg.HasDynamics) return ApiError.Bad("500", "CRM is not configured.");
    if (string.IsNullOrEmpty(r.Code) || !await crm.VerificationCodeValidAsync(r.Code, consume: true))
        return ApiError.Bad("030", "Verification code error.");
    var lang = await crm.OptionSetValueAsync("contact", "new_jezyk",
        (r.Culture ?? "en").Substring(0, Math.Min(2, (r.Culture ?? "en").Length)).ToUpperInvariant());
    var contactId = await crm.CreateContactAsync(r, lang);
    var password = string.IsNullOrEmpty(r.Password) ? Guid.NewGuid().ToString("N") + "Aa1!" : r.Password;
    var user = await accounts.CreateAsync(r.Login!, password, r.Email, r.Phone, contactId.ToString());
    return Results.Json(tokens.Response(user.UserId, user.UserName, r.AccountType ?? ""));
});
app.MapPost("/api/Register/RegisterCustomerInSql", async (HttpRequest req, LegacyConfig cfg, IMobileAccountRepository accounts) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    JsonElement body; try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
    catch { return ApiError.Bad("502", "Invalid request."); }
    var r = RegisterRequest.Parse(body);
    if (await accounts.FindByUserNameAsync(r.Login ?? "") != null) return ApiError.Bad("030", "User not registered.");
    if (!string.IsNullOrEmpty(r.Phone) && await accounts.PhoneExistsAsync(r.Phone))
        return ApiError.Bad("030", "User with this phone number already exists");
    var user = await accounts.CreateAsync(r.Login!, r.Password ?? "", r.Email, r.Phone, r.GuidValue ?? "");
    return Results.Ok(user.UserId);
});
app.MapPost("/api/Register/CheckVerificationCode", async (HttpRequest req, LegacyConfig cfg, IDataverseRepository crm) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    JsonElement body; try { body = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body); }
    catch { return ApiError.Bad("502", "Invalid request."); }
    var code = body.TryGetProperty("Code", out var v) ? v.GetString() : body.TryGetProperty("code", out var v2) ? v2.GetString() : null;
    if (string.IsNullOrEmpty(code)) return ApiError.Bad("006", "Invalid code.");
    return await crm.VerificationCodeValidAsync(code, consume: false)
        ? Results.NoContent() : ApiError.Bad("006", "Invalid code.");
});
app.MapGet("/api/Account/TokenTest", (HttpRequest req, LegacyConfig cfg, TokenService tokens) =>
    !Auth.HasAppKey(req, cfg) ? ApiError.ApiKeyUnauthorized()
    : tokens.Validate(Auth.Bearer(req)) != null ? Results.Ok(true) : ApiError.TokenUnauthorized());
app.MapGet("/api/Authentication/IsTokenValid", (HttpRequest req, LegacyConfig cfg, TokenService tokens) =>
    !Auth.HasAppKey(req, cfg) ? ApiError.ApiKeyUnauthorized()
    : tokens.Validate(Auth.Bearer(req)) != null ? Results.NoContent() : ApiError.Bad("280", "Token is not valid."));
app.MapGet("/api/Account/GetUserData", async (HttpRequest req, LegacyConfig cfg, TokenService tokens,
    IMobileAccountRepository accounts, IDataverseRepository crm) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    var c = tokens.Validate(Auth.Bearer(req));
    if (c == null) return ApiError.TokenUnauthorized();
    // Legacy: LoggedUserDetails(UserId).useridcrm -> CRM contact. A missing
    // SQL row / unparsable CRM id / missing contact was an unhandled 500;
    // here it is the stage-wide 400 {code:"500"} shape, no detail leaked.
    var user = await accounts.FindByIdAsync(c.UserId);
    if (user == null || !Guid.TryParse(user.UserIdCrm, out var contactId))
        return ApiError.Bad("500", "User profile is not available.");
    if (!cfg.HasDynamics) return ApiError.Bad("500", "CRM is not configured.");
    try
    {
        var culture = req.Headers["Culture"].FirstOrDefault();
        var profile = await crm.GetUserProfileAsync(contactId, culture);
        if (profile == null) return ApiError.Bad("500", "User profile is not available.");
        return Results.Json(UserProfileMapper.Build(profile, culture));
    }
    catch { return ApiError.Bad("500", "User profile is not available."); }
});

// ---- Tenants/Receptionist billing (stage 4C, legacy ReceptionistController) ----
// Legacy controller is AllowAnonymous: no global Api-Key on these routes.
// Tenant access = per-tenant x-api-key OR Bearer matching the tenant owner;
// provision creation also accepts the shared app Api-Key (legacy installs).
TenantAuthContext TenantAuth(HttpRequest req, LegacyConfig cfg, TokenService tokens)
{
    var claims = tokens.Validate(Auth.Bearer(req));
    var ids = new List<string>();
    if (claims != null)
    {
        // Legacy canonical owner = token user name; id GUID also recognised.
        if (!string.IsNullOrWhiteSpace(claims.UserName)) ids.Add(claims.UserName.Trim());
        if (!string.IsNullOrWhiteSpace(claims.UserId)
            && !ids.Contains(claims.UserId.Trim(), StringComparer.OrdinalIgnoreCase))
            ids.Add(claims.UserId.Trim());
    }
    var expected = cfg.ApiKey;
    var providedAppKey = req.Headers["Api-Key"].FirstOrDefault();
    var appKeyValid = !string.IsNullOrWhiteSpace(expected)
        && providedAppKey != null
        && TenantFactory.FixedTimeEquals(providedAppKey, expected.Trim());
    return new TenantAuthContext(ids,
        req.Headers["x-api-key"].FirstOrDefault(),
        !string.IsNullOrWhiteSpace(Auth.Bearer(req)), appKeyValid);
}
IResult Billing(BillingResult r) =>
    r.Body == null ? Results.StatusCode(r.Status) : Results.Json(r.Body, statusCode: r.Status);
async Task<JsonElement?> ReadJsonBody(HttpRequest req)
{
    try
    {
        var raw = await new StreamReader(req.Body).ReadToEndAsync();
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return JsonSerializer.Deserialize<JsonElement>(raw);
    }
    catch { return null; }
}
string? BodyStr(JsonElement? body, params string[] names)
{
    if (body == null || body.Value.ValueKind != JsonValueKind.Object) return null;
    foreach (var prop in body.Value.EnumerateObject())
        if (names.Any(n => string.Equals(n, prop.Name, StringComparison.OrdinalIgnoreCase))
            && prop.Value.ValueKind == JsonValueKind.String)
            return prop.Value.GetString();
    return null;
}
async Task<IResult> Provision(HttpRequest req, LegacyConfig cfg, TokenService tokens,
    BillingService billing)
{
    var body = await ReadJsonBody(req);
    var provisionReq = new ReceptionistProvisionRequest(
        BodyStr(body, "user_id", "userId"), BodyStr(body, "email"),
        BodyStr(body, "business_name", "businessName"),
        BodyStr(body, "owner_name", "ownerName"), BodyStr(body, "phone"),
        BodyStr(body, "language"), BodyStr(body, "country"));
    return Billing(await billing.ProvisionAsync(provisionReq, TenantAuth(req, cfg, tokens)));
}
app.MapPost("/api/tenants/provision", Provision);
// Stage-1 skeleton alias, now returning the legacy tenant-info format.
app.MapPost("/api/tenants", Provision);
app.MapGet("/api/tenants/{tenantId}", (string tenantId, HttpRequest req, LegacyConfig cfg,
    TokenService tokens, BillingService billing) =>
    Billing(billing.GetTenant(tenantId, TenantAuth(req, cfg, tokens))));
app.MapPut("/api/tenants/{tenantId}/config", async (string tenantId, HttpRequest req,
    LegacyConfig cfg, TokenService tokens, BillingService billing) =>
{
    ReceptionistConfig? config = null;
    try
    {
        var raw = await new StreamReader(req.Body).ReadToEndAsync();
        if (!string.IsNullOrWhiteSpace(raw))
            config = JsonSerializer.Deserialize<ReceptionistConfig>(raw,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }
    catch { config = null; }
    return Billing(await billing.SaveConfigAsync(tenantId, config,
        TenantAuth(req, cfg, tokens)));
});
app.MapGet("/api/tenants/{tenantId}/billing/usage", (string tenantId, HttpRequest req,
    LegacyConfig cfg, TokenService tokens, BillingService billing) =>
    Billing(billing.GetUsage(tenantId, TenantAuth(req, cfg, tokens))));
async Task<ReceptionistCheckoutRequest> CheckoutReq(HttpRequest req)
{
    var body = await ReadJsonBody(req);
    return new ReceptionistCheckoutRequest(BodyStr(body, "plan"),
        BodyStr(body, "country"), BodyStr(body, "email"));
}
app.MapPost("/api/tenants/{tenantId}/billing/subscribe-native",
    async (string tenantId, HttpRequest req, LegacyConfig cfg, TokenService tokens,
        BillingService billing) => Billing(await billing.SubscribeNativeAsync(
            tenantId, await CheckoutReq(req), TenantAuth(req, cfg, tokens))));
app.MapPost("/api/tenants/{tenantId}/billing/checkout",
    async (string tenantId, HttpRequest req, LegacyConfig cfg, TokenService tokens,
        BillingService billing) => Billing(await billing.CreateCheckoutAsync(
            tenantId, await CheckoutReq(req), TenantAuth(req, cfg, tokens))));
// Stage 5A billing pix/verify/cancel (legacy ReceptionistController routes).
app.MapPost("/api/tenants/{tenantId}/billing/pix",
    async (string tenantId, HttpRequest req, LegacyConfig cfg, TokenService tokens,
        BillingService billing) =>
    {
        var body = await ReadJsonBody(req);
        var pixReq = new ReceptionistPixRequest(BodyStr(body, "plan"),
            BodyStr(body, "payerName"), BodyStr(body, "payerEmail"),
            BodyStr(body, "taxId"));
        return Billing(await billing.CreatePixAsync(
            tenantId, pixReq, TenantAuth(req, cfg, tokens)));
    });
app.MapPost("/api/tenants/{tenantId}/billing/verify",
    async (string tenantId, HttpRequest req, LegacyConfig cfg, TokenService tokens,
        BillingService billing) =>
    {
        var body = await ReadJsonBody(req);
        var verifyReq = new ReceptionistVerifyPaymentRequest(
            BodyStr(body, "paymentIntentId"), BodyStr(body, "subscriptionId"),
            BodyStr(body, "plan"), BodyStr(body, "country"));
        return Billing(await billing.VerifyPaymentAsync(
            tenantId, verifyReq, TenantAuth(req, cfg, tokens)));
    });
app.MapPost("/api/tenants/{tenantId}/billing/cancel",
    async (string tenantId, HttpRequest req, LegacyConfig cfg, TokenService tokens,
        BillingService billing) => Billing(await billing.CancelSubscriptionAsync(
            tenantId, TenantAuth(req, cfg, tokens))));
app.MapPost("/api/billing/stripe-webhook", async (HttpRequest req, BillingService billing) =>
{
    var payload = await new StreamReader(req.Body).ReadToEndAsync();
    return Billing(await billing.StripeWebhookAsync(payload,
        req.Headers["Stripe-Signature"].FirstOrDefault()));
});
app.MapMarketplace(); // stage 4A: Service/Provider/Client/Dictionaries/Notifications
app.MapCommunityFinance(); // stage 5C: Community/Finance/RealEstate
app.MapPaymentCheckout(); // stage 5C: Payment (Stripe) / Checkout (Braintree)
app.MapReceptionistVoice(); // stage 5B: voices/live-token/calls/bookings/Twilio
app.Run();
public partial class Program { }
