using System.Text.Json;
using ServiceApp.MobileApi;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<PlanCatalog>();
builder.Services.AddSingleton<TenantStore>();
var app = builder.Build();

// Legacy contract: GET /api/Account/healthCheck -> 200
app.MapGet("/api/Account/healthCheck", () => Results.Ok(new { status = "ok" }));
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Legacy contract: GET /api/billing/plans?country=XX (public)
app.MapGet("/api/billing/plans", (string? country, PlanCatalog catalog) =>
    Results.Ok(catalog.ForCountry(country)));

// Tenant/Receptionist skeleton. Auth mirrors legacy: Api-Key app header +
// per-tenant x-api-key; provisioning additionally requires Bearer login token.
app.MapPost("/api/tenants", (HttpRequest req, TenantStore store) =>
{
    if (!Auth.HasAppKey(req)) return Results.Unauthorized();
    var tenant = store.Provision(req.Headers["X-User-Id"].FirstOrDefault() ?? "");
    return Results.Ok(tenant);
});
app.MapGet("/api/tenants/{tenantId}/billing/usage", (string tenantId, HttpRequest req, TenantStore store) =>
    store.Authorize(tenantId, req) ? Results.Ok(new { tenantId, minutesUsed = 0, minutesIncluded = 0 })
                                   : Results.Unauthorized());
app.MapPost("/api/tenants/{tenantId}/billing/subscribe-native", (string tenantId, HttpRequest req, TenantStore store) =>
    store.Authorize(tenantId, req) ? Results.StatusCode(501) : Results.Unauthorized());
app.MapPost("/api/tenants/{tenantId}/billing/checkout", (string tenantId, HttpRequest req, TenantStore store) =>
    store.Authorize(tenantId, req) ? Results.StatusCode(501) : Results.Unauthorized());

// Stripe webhook: signature verification ported in stage 4; unsigned -> 400 like legacy.
app.MapPost("/api/billing/stripe-webhook", (HttpRequest req) =>
    string.IsNullOrEmpty(req.Headers["Stripe-Signature"]) ? Results.BadRequest() : Results.StatusCode(501));

app.Run();

public partial class Program { }
