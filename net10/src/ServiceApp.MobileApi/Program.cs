using System.Text.Json;
using ServiceApp.MobileApi;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<LegacyConfig>();
builder.Services.AddSingleton<PlanCatalog>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<IMobileAccountRepository, InMemoryAccountRepository>();
builder.Services.AddSingleton<ITenantRepository, InMemoryTenantRepository>();
builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
builder.Services.AddSingleton<IDataverseClientFactory, DataverseClientFactory>();
var app = builder.Build();

// Legacy: GET /api/Account/healthCheck -> 200 "Hello from the other side!"
app.MapGet("/api/Account/healthCheck", (HttpRequest req, LegacyConfig cfg) =>
    Auth.HasAppKey(req, cfg) ? Results.Ok("Hello from the other side!") : ApiError.ApiKeyUnauthorized());
app.MapGet("/health", (LegacyConfig cfg) => Results.Ok(new { status = "ok", config = cfg.Presence() }));

app.MapGet("/api/billing/plans", (string? country, PlanCatalog catalog) =>
    Results.Ok(catalog.ForCountry(country)));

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
// Social login: raw JSON string body, no auto-registration. Provider token
// verification (Apple JWKS/Google tokeninfo/Facebook debug_token) is stage 3;
// until then fail with the same legacy codes as an invalid token.
foreach (var (path, code) in new[]{("/api/Account/AppleLogin","608"),("/api/Account/GoogleLogin","510"),("/api/Account/FacebookLogin","610")})
    app.MapPost(path, async (HttpRequest req, LegacyConfig cfg) =>
    {
        if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
        var raw = await new StreamReader(req.Body).ReadToEndAsync();
        if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "\"\"") return Results.BadRequest();
        return ApiError.Bad(code, "Invalid token.");
    });
app.MapGet("/api/Account/TokenTest", (HttpRequest req, LegacyConfig cfg, TokenService tokens) =>
    !Auth.HasAppKey(req, cfg) ? ApiError.ApiKeyUnauthorized()
    : tokens.Validate(Auth.Bearer(req)) != null ? Results.Ok(true) : ApiError.TokenUnauthorized());
app.MapGet("/api/Authentication/IsTokenValid", (HttpRequest req, LegacyConfig cfg, TokenService tokens) =>
    !Auth.HasAppKey(req, cfg) ? ApiError.ApiKeyUnauthorized()
    : tokens.Validate(Auth.Bearer(req)) != null ? Results.NoContent() : ApiError.Bad("280", "Token is not valid."));
app.MapGet("/api/Account/GetUserData", (HttpRequest req, LegacyConfig cfg, TokenService tokens) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    var c = tokens.Validate(Auth.Bearer(req));
    if (c == null) return ApiError.TokenUnauthorized();
    // Legacy UserProfile field names; CRM/SQL fields fill in stage 3.
    return Results.Ok(new { userId = c.UserId, name = (string?)null, lastName = (string?)null,
        image = (string?)null, email = (string?)null, street = (string?)null, streetId = (string?)null,
        number = (string?)null, postalCode = (string?)null, postalCodeId = (string?)null,
        city = (string?)null, cityId = (string?)null, country = (string?)null, countryId = (string?)null,
        aiReceptionist = false, phone = (string?)null, companyName = (string?)null, nip = (string?)null,
        companyDescription = (string?)null, accountType = c.AccountTypeId, accountName = (string?)null,
        companyBusinessAreaId = (string?)null, companyBusinessArea = (string?)null,
        providedServices = Array.Empty<object>(), creditCard = (object?)null,
        lng = (double?)null, lat = (double?)null, orderAcceptingFee = false,
        priceList = (string?)null, convertBalance = false, apartments = Array.Empty<object>() });
});

// ---- Tenants/Receptionist: Api-Key + Bearer to provision, x-api-key per tenant ----
app.MapPost("/api/tenants", (HttpRequest req, LegacyConfig cfg, TokenService tokens, ITenantRepository tenants) =>
{
    if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
    var c = tokens.Validate(Auth.Bearer(req));
    if (c == null) return ApiError.TokenUnauthorized();
    return Results.Ok(tenants.ProvisionOrGetByOwner(c.UserId));
});
bool TenantOk(string id, HttpRequest req, LegacyConfig cfg, ITenantRepository t) =>
    Auth.HasAppKey(req, cfg) && t.Authorize(id, req.Headers["x-api-key"].FirstOrDefault());
app.MapGet("/api/tenants/{tenantId}/billing/usage", (string tenantId, HttpRequest req, LegacyConfig cfg, ITenantRepository t) =>
    TenantOk(tenantId, req, cfg, t) ? Results.Ok(new { tenantId, minutesUsed = 0, minutesIncluded = 0 }) : ApiError.TokenUnauthorized());
app.MapPost("/api/tenants/{tenantId}/billing/subscribe-native", (string tenantId, HttpRequest req, LegacyConfig cfg, ITenantRepository t) =>
    TenantOk(tenantId, req, cfg, t) ? Results.StatusCode(501) : ApiError.TokenUnauthorized());
app.MapPost("/api/tenants/{tenantId}/billing/checkout", (string tenantId, HttpRequest req, LegacyConfig cfg, ITenantRepository t) =>
    TenantOk(tenantId, req, cfg, t) ? Results.StatusCode(501) : ApiError.TokenUnauthorized());
app.MapPost("/api/billing/stripe-webhook", (HttpRequest req) =>
    string.IsNullOrEmpty(req.Headers["Stripe-Signature"]) ? Results.BadRequest() : Results.StatusCode(501));
app.Run();
public partial class Program { }
