using System.Collections.Concurrent;
namespace ServiceApp.MobileApi;
// Stage-1 in-memory skeleton. Stage 2 replaces this with SQL (DefaultConnection)
// so tenants survive restarts - the legacy in-memory fallback lost tenants.
public record Tenant(string TenantId, string ApiKey, string UserId);
public class TenantStore
{
    private readonly ConcurrentDictionary<string, Tenant> _tenants = new();
    public Tenant Provision(string userId)
    {
        var t = new Tenant(Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), userId);
        _tenants[t.TenantId] = t;
        return t;
    }
    public bool Authorize(string tenantId, HttpRequest req) =>
        Auth.HasAppKey(req)
        && _tenants.TryGetValue(tenantId, out var t)
        && req.Headers.TryGetValue("x-api-key", out var k) && k == t.ApiKey;
}
