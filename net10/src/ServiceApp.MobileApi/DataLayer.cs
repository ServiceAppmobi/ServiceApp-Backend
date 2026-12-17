using System.Collections.Concurrent;
namespace ServiceApp.MobileApi;
// Stage 3: real SQL + Dataverse behind these interfaces. Same stores as legacy: SQL DefaultConnection
// (AspNetUsers/AspNetUserDetails/ReceptionistTenants...) and Dynamics CRM
// MicrosoftDynamicsCRM (Contact=user, Account=provider company).
// Real SQL (Microsoft.Data.SqlClient) and Dataverse
// (Microsoft.PowerPlatform.Dataverse.Client ServiceClient, singleton) plug in
// behind these interfaces once live connection-string parameter NAMES are
// confirmed (AuthType etc.) - values stay server-side only.
public record MobileUser(string UserId, string UserName, string? Email, string AccountTypeId, string? UserIdCrm)
{ public string? PasswordHash { get; init; } public string? FirstName { get; init; } public string? LastName { get; init; } public string? Phone { get; init; } }
public interface IMobileAccountRepository
{
    Task<MobileUser?> FindByEmailAsync(string email);
    Task<MobileUser?> FindByUserNameAsync(string userName);
    Task<bool> CheckPasswordAsync(MobileUser user, string password);
    Task<MobileUser?> FindByIdAsync(string id);
    Task<bool> EmailExistsAsync(string email);
    Task<bool> PhoneExistsAsync(string phone);
    Task<MobileUser> CreateAsync(string login, string password, string? email, string? phone, string crmId);
}
public interface ITenantRepository
{
    // Stage-1/3 summary shape, kept for existing callers/tests.
    Tenant ProvisionOrGetByOwner(string ownerUserId);
    bool Authorize(string tenantId, string? tenantApiKey);
    // Stage 4C: legacy ReceptionistStore tenant operations.
    ReceptionistTenant ProvisionOrGetByOwner(string? ownerUserId, string? businessName,
        string? ownerName, string? phone, string? language);
    ReceptionistTenant? GetTenant(string? tenantId);
    ReceptionistTenant? GetTenantByOwner(string? ownerUserId);
    ReceptionistTenant? FindTenantByStripeSubscriptionId(string? subscriptionId);
    ReceptionistTenant? FindTenantByStripeCustomerId(string? customerId);
    void SaveTenant(ReceptionistTenant tenant);
    ReceptionistAccountLinkage GetAccountLinkage(IEnumerable<string> authenticatedIds);
}

public static class TenantFactory
{
    public static string NormalizeDigits(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? "" : new string(phone.Where(char.IsDigit).ToArray());
    public static string NormalizeBcp47(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return "pt-BR";
        var l = lang.Trim().ToLowerInvariant();
        if (l.StartsWith("pt")) return "pt-BR";
        if (l.StartsWith("es")) return "es-ES";
        if (l.StartsWith("fr")) return "fr-FR";
        if (l.StartsWith("pl")) return "pl-PL";
        if (l.StartsWith("de")) return "de-DE";
        if (l.StartsWith("it")) return "it-IT";
        if (l.StartsWith("nl")) return "nl-NL";
        if (l.StartsWith("en")) return "en-US";
        return lang.Trim();
    }
    public static ReceptionistTenant Create(string? ownerUserId, string? businessName,
        string? ownerName, string? phone, string? language, string defaultTwilioNumber)
    {
        var cfg = ReceptionistConfig.CreateDefault();
        if (!string.IsNullOrWhiteSpace(businessName)) cfg.BusinessName = businessName.Trim();
        if (!string.IsNullOrWhiteSpace(ownerName)) cfg.OwnerName = ownerName.Trim();
        if (!string.IsNullOrWhiteSpace(phone)) cfg.TransferNumber = phone.Trim();
        if (!string.IsNullOrWhiteSpace(language)) cfg.VoiceLanguage = NormalizeBcp47(language);
        return new ReceptionistTenant
        {
            TenantId = Guid.NewGuid().ToString("D"),
            OwnerUserId = ownerUserId,
            ApiKey = Guid.NewGuid().ToString("N"),
            TwilioNumber = defaultTwilioNumber,
            PlanId = "free",
            MinutesUsed = 0,
            MinutesLimit = 15,
            PaymentFailed = false,
            CreatedAtUtc = DateTime.UtcNow,
            Config = cfg
        };
    }
    public static bool FixedTimeEquals(string? a, string? b)
    {
        if (a == null || b == null) return false;
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(a), System.Text.Encoding.UTF8.GetBytes(b));
    }
}
public interface IDataverseClientFactory { bool IsConfigured { get; } }
public interface ISqlConnectionFactory { bool IsConfigured { get; } }
// In-memory fallback only (dev/tests). Production must use SQL so tenants and
// users survive restarts - legacy in-memory fallback lost tenants.
public class InMemoryAccountRepository : IMobileAccountRepository
{
    public Task<MobileUser?> FindByEmailAsync(string email) => Task.FromResult<MobileUser?>(null);
    public Task<MobileUser?> FindByUserNameAsync(string userName) => Task.FromResult<MobileUser?>(null);
    public Task<bool> CheckPasswordAsync(MobileUser user, string password) => Task.FromResult(false);
    public Task<MobileUser?> FindByIdAsync(string id) => Task.FromResult<MobileUser?>(null);
    public Task<bool> EmailExistsAsync(string email) => Task.FromResult(false);
    public Task<bool> PhoneExistsAsync(string phone) => Task.FromResult(false);
    public Task<MobileUser> CreateAsync(string login, string password, string? email, string? phone, string crmId)
        => Task.FromResult(new MobileUser(Guid.NewGuid().ToString(), login, email, "", crmId));
}
public record Tenant(string TenantId, string ApiKey, string UserId);
// In-memory only when DefaultConnection is absent (dev/tests), as legacy.
public class InMemoryTenantRepository : ITenantRepository
{
    private readonly ConcurrentDictionary<string, ReceptionistTenant> _byId =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly string _defaultTwilioNumber;
    private readonly object _provisionLock = new();
    public InMemoryTenantRepository() : this("+19546338254") { }
    public InMemoryTenantRepository(string defaultTwilioNumber) =>
        _defaultTwilioNumber = defaultTwilioNumber;

    public Tenant ProvisionOrGetByOwner(string ownerUserId)
    {
        var t = ProvisionOrGetByOwner(ownerUserId, null, null, null, null);
        return new Tenant(t.TenantId, t.ApiKey, t.OwnerUserId ?? "");
    }
    public bool Authorize(string tenantId, string? tenantApiKey)
    {
        var t = GetTenant(tenantId);
        return t != null && !string.IsNullOrWhiteSpace(tenantApiKey)
            && TenantFactory.FixedTimeEquals(tenantApiKey.Trim(), t.ApiKey);
    }
    public ReceptionistTenant ProvisionOrGetByOwner(string? ownerUserId, string? businessName,
        string? ownerName, string? phone, string? language)
    {
        lock (_provisionLock)
        {
            if (!string.IsNullOrWhiteSpace(ownerUserId))
            {
                var existing = GetTenantByOwner(ownerUserId);
                if (existing != null) return existing;
            }
            var record = TenantFactory.Create(ownerUserId, businessName, ownerName,
                phone, language, _defaultTwilioNumber);
            SaveTenant(record);
            return record;
        }
    }
    public ReceptionistTenant? GetTenant(string? tenantId) =>
        !string.IsNullOrWhiteSpace(tenantId) && _byId.TryGetValue(tenantId, out var t) ? t : null;
    public ReceptionistTenant? GetTenantByOwner(string? ownerUserId) =>
        string.IsNullOrWhiteSpace(ownerUserId) ? null
        : _byId.Values.OrderBy(t => t.CreatedAtUtc)
            .FirstOrDefault(t => string.Equals(t.OwnerUserId, ownerUserId,
                StringComparison.OrdinalIgnoreCase));
    public ReceptionistTenant? FindTenantByStripeSubscriptionId(string? subscriptionId) =>
        string.IsNullOrWhiteSpace(subscriptionId) ? null
        : _byId.Values.FirstOrDefault(t =>
            string.Equals(t.StripeSubscriptionId, subscriptionId, StringComparison.Ordinal));
    public ReceptionistTenant? FindTenantByStripeCustomerId(string? customerId) =>
        string.IsNullOrWhiteSpace(customerId) ? null
        : _byId.Values.FirstOrDefault(t =>
            string.Equals(t.StripeCustomerId, customerId, StringComparison.Ordinal));
    public void SaveTenant(ReceptionistTenant tenant)
    {
        if (tenant == null) return;
        tenant.Config ??= ReceptionistConfig.CreateDefault();
        _byId[tenant.TenantId] = tenant;
    }
    public ReceptionistAccountLinkage GetAccountLinkage(IEnumerable<string> authenticatedIds)
    {
        var linkage = new ReceptionistAccountLinkage();
        foreach (var id in authenticatedIds ?? Enumerable.Empty<string>())
            linkage.AddOwnerId(id);
        return linkage;
    }
    // Stage 5B: phone-number tenant lookup (Twilio webhook) in dev/tests.
    public List<ReceptionistTenant> AllTenants() =>
        _byId.Values.OrderByDescending(t => t.CreatedAtUtc).ToList();
}
