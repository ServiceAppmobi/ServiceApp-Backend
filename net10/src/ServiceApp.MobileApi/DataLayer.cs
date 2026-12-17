using System.Collections.Concurrent;
namespace ServiceApp.MobileApi;
// Stage 2 data-layer skeleton. Same stores as legacy: SQL DefaultConnection
// (AspNetUsers/AspNetUserDetails/ReceptionistTenants...) and Dynamics CRM
// MicrosoftDynamicsCRM (Contact=user, Account=provider company).
// Real SQL (Microsoft.Data.SqlClient) and Dataverse
// (Microsoft.PowerPlatform.Dataverse.Client ServiceClient, singleton) plug in
// behind these interfaces once live connection-string parameter NAMES are
// confirmed (AuthType etc.) - values stay server-side only.
public record MobileUser(string UserId, string UserName, string? Email, string AccountTypeId, string? UserIdCrm);
public interface IMobileAccountRepository
{
    Task<MobileUser?> FindByEmailAsync(string email);
    Task<MobileUser?> FindByUserNameAsync(string userName);
    Task<bool> CheckPasswordAsync(MobileUser user, string password);
}
public interface ITenantRepository
{
    Tenant ProvisionOrGetByOwner(string ownerUserId);
    bool Authorize(string tenantId, string? tenantApiKey);
}
public interface IDataverseClientFactory { bool IsConfigured { get; } }
public interface ISqlConnectionFactory { bool IsConfigured { get; } }
public class SqlConnectionFactory : ISqlConnectionFactory
{
    private readonly LegacyConfig _c; public SqlConnectionFactory(LegacyConfig c) => _c = c;
    public bool IsConfigured => _c.HasSql;
}
public class DataverseClientFactory : IDataverseClientFactory
{
    private readonly LegacyConfig _c; public DataverseClientFactory(LegacyConfig c) => _c = c;
    public bool IsConfigured => _c.HasDynamics;
}
// In-memory fallback only (dev/tests). Production must use SQL so tenants and
// users survive restarts - legacy in-memory fallback lost tenants.
public class InMemoryAccountRepository : IMobileAccountRepository
{
    public Task<MobileUser?> FindByEmailAsync(string email) => Task.FromResult<MobileUser?>(null);
    public Task<MobileUser?> FindByUserNameAsync(string userName) => Task.FromResult<MobileUser?>(null);
    public Task<bool> CheckPasswordAsync(MobileUser user, string password) => Task.FromResult(false);
}
public record Tenant(string TenantId, string ApiKey, string UserId);
public class InMemoryTenantRepository : ITenantRepository
{
    private readonly ConcurrentDictionary<string, Tenant> _byId = new();
    private readonly ConcurrentDictionary<string, Tenant> _byOwner = new();
    public Tenant ProvisionOrGetByOwner(string ownerUserId) =>
        _byOwner.GetOrAdd(ownerUserId, owner =>
        {
            var t = new Tenant(Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), owner);
            _byId[t.TenantId] = t; return t;
        });
    public bool Authorize(string tenantId, string? tenantApiKey) =>
        !string.IsNullOrEmpty(tenantApiKey) && _byId.TryGetValue(tenantId, out var t) && t.ApiKey == tenantApiKey;
}
