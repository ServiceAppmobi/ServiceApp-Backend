using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;
namespace ServiceApp.MobileApi;

// SQL tenant store: same DefaultConnection, same dbo.ReceptionistTenants
// table/columns as legacy ReceptionistStore. Schema is ensured on first
// access (legacy DDL for the tenants table); when SQL is configured but
// unreachable, operations throw so callers return 503 JSON and the apps
// keep their tenant link instead of unlinking on a 401.
public class SqlTenantRepository : ITenantRepository
{
    private readonly SqlConnectionFactory _sql;
    private readonly LegacyConfig _cfg;
    private readonly object _schemaLock = new();
    private bool _schemaEnsured;
    private bool _sqlAvailable;
    private DateTime _lastSchemaAttemptUtc = DateTime.MinValue;
    private const int SqlConnectTimeoutSeconds = 5;
    private const int SqlCommandTimeoutSeconds = 8;
    private static readonly TimeSpan SchemaRetryInterval = TimeSpan.FromSeconds(60);
    private static readonly JsonSerializerOptions ConfigJsonOptions = new()
        { PropertyNameCaseInsensitive = true };

    public SqlTenantRepository(SqlConnectionFactory sql, LegacyConfig cfg)
    { _sql = sql; _cfg = cfg; }
    // Stage-3 constructor compatibility.
    public SqlTenantRepository(SqlConnectionFactory sql)
        : this(sql, new LegacyConfig(new ConfigurationBuilder().Build())) { }

    private SqlConnection CreateConnection()
    {
        var raw = _cfg.DefaultConnection;
        if (string.IsNullOrEmpty(raw)) return _sql.Create();
        try
        {
            var builder = new SqlConnectionStringBuilder(raw);
            if (builder.ConnectTimeout <= 0 || builder.ConnectTimeout > SqlConnectTimeoutSeconds)
                builder.ConnectTimeout = SqlConnectTimeoutSeconds;
            return new SqlConnection(builder.ConnectionString);
        }
        catch { return new SqlConnection(raw); }
    }

    private void EnsureSchema()
    {
        if (_schemaEnsured && _sqlAvailable) return;
        if (_schemaEnsured && !_sqlAvailable
            && DateTime.UtcNow - _lastSchemaAttemptUtc < SchemaRetryInterval) return;
        lock (_schemaLock)
        {
            if (_schemaEnsured && _sqlAvailable) return;
            if (_schemaEnsured && !_sqlAvailable
                && DateTime.UtcNow - _lastSchemaAttemptUtc < SchemaRetryInterval) return;
            _lastSchemaAttemptUtc = DateTime.UtcNow;
            try
            {
                using var conn = CreateConnection();
                conn.Open();
                using var cmd = new SqlCommand(TenantsDdl, conn)
                    { CommandTimeout = SqlCommandTimeoutSeconds };
                cmd.ExecuteNonQuery();
                _sqlAvailable = true;
            }
            catch { _sqlAvailable = false; }
            finally { _schemaEnsured = true; }
        }
    }
    private void ThrowIfSqlUnavailable()
    {
        EnsureSchema();
        if (!_sqlAvailable)
            throw new InvalidOperationException("Receptionist store temporarily unavailable.");
    }

    private const string TenantsDdl = @"
IF OBJECT_ID('dbo.ReceptionistTenants', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ReceptionistTenants (
        TenantId NVARCHAR(64) NOT NULL PRIMARY KEY,
        OwnerUserId NVARCHAR(128) NULL,
        ApiKey NVARCHAR(128) NOT NULL,
        TwilioNumber NVARCHAR(32) NULL,
        PlanId NVARCHAR(32) NOT NULL DEFAULT 'free',
        MinutesUsed INT NOT NULL DEFAULT 0,
        MinutesLimit INT NOT NULL DEFAULT 15,
        StripeCustomerId NVARCHAR(128) NULL,
        StripeSubscriptionId NVARCHAR(128) NULL,
        PaymentFailed BIT NOT NULL DEFAULT 0,
        ApnsToken NVARCHAR(256) NULL,
        FcmToken NVARCHAR(256) NULL,
        ConfigJson NVARCHAR(MAX) NULL,
        PaidUntilUtc DATETIME2 NULL,
        CreatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_ReceptionistTenants_Owner ON dbo.ReceptionistTenants(OwnerUserId);
    CREATE INDEX IX_ReceptionistTenants_Twilio ON dbo.ReceptionistTenants(TwilioNumber);
END
IF COL_LENGTH('dbo.ReceptionistTenants', 'PaidUntilUtc') IS NULL
    ALTER TABLE dbo.ReceptionistTenants ADD PaidUntilUtc DATETIME2 NULL;
IF COL_LENGTH('dbo.ReceptionistTenants', 'StripePriceId') IS NULL
    ALTER TABLE dbo.ReceptionistTenants ADD StripePriceId NVARCHAR(128) NULL;
IF COL_LENGTH('dbo.ReceptionistTenants', 'SubscriptionStatus') IS NULL
    ALTER TABLE dbo.ReceptionistTenants ADD SubscriptionStatus NVARCHAR(64) NULL;
IF COL_LENGTH('dbo.ReceptionistTenants', 'CurrentPeriodEndUtc') IS NULL
    ALTER TABLE dbo.ReceptionistTenants ADD CurrentPeriodEndUtc DATETIME2 NULL;
IF COL_LENGTH('dbo.ReceptionistTenants', 'CancelAtPeriodEnd') IS NULL
    ALTER TABLE dbo.ReceptionistTenants ADD CancelAtPeriodEnd BIT NOT NULL DEFAULT 0;
IF COL_LENGTH('dbo.ReceptionistTenants', 'Country') IS NULL
    ALTER TABLE dbo.ReceptionistTenants ADD Country NVARCHAR(8) NULL;
IF COL_LENGTH('dbo.ReceptionistTenants', 'Region') IS NULL
    ALTER TABLE dbo.ReceptionistTenants ADD Region NVARCHAR(16) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ReceptionistTenants_StripeSubscription' AND object_id = OBJECT_ID('dbo.ReceptionistTenants'))
    CREATE INDEX IX_ReceptionistTenants_StripeSubscription ON dbo.ReceptionistTenants(StripeSubscriptionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ReceptionistTenants_StripeCustomer' AND object_id = OBJECT_ID('dbo.ReceptionistTenants'))
    CREATE INDEX IX_ReceptionistTenants_StripeCustomer ON dbo.ReceptionistTenants(StripeCustomerId);";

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
        ThrowIfSqlUnavailable();
        if (!string.IsNullOrWhiteSpace(ownerUserId))
        {
            var existing = GetTenantByOwner(ownerUserId);
            if (existing != null) return existing;
        }
        var record = TenantFactory.Create(ownerUserId, businessName, ownerName, phone,
            language, _cfg.DefaultTwilioNumber);
        SaveTenant(record);
        return record;
    }

    private ReceptionistTenant? QueryOne(string sql, string param, string value)
    {
        ThrowIfSqlUnavailable();
        using var conn = CreateConnection(); conn.Open();
        using var cmd = new SqlCommand(sql, conn) { CommandTimeout = SqlCommandTimeoutSeconds };
        cmd.Parameters.AddWithValue(param, value);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadTenant(r) : null;
    }
    public ReceptionistTenant? GetTenant(string? tenantId) =>
        string.IsNullOrWhiteSpace(tenantId) ? null
        : QueryOne("SELECT TOP 1 * FROM dbo.ReceptionistTenants WHERE TenantId = @id", "@id", tenantId);
    public ReceptionistTenant? GetTenantByOwner(string? ownerUserId) =>
        string.IsNullOrWhiteSpace(ownerUserId) ? null
        : QueryOne("SELECT TOP 1 * FROM dbo.ReceptionistTenants WHERE OwnerUserId = @owner ORDER BY CreatedAtUtc ASC",
            "@owner", ownerUserId);
    public ReceptionistTenant? FindTenantByStripeSubscriptionId(string? subscriptionId) =>
        string.IsNullOrWhiteSpace(subscriptionId) ? null
        : QueryOne("SELECT TOP 1 * FROM dbo.ReceptionistTenants WHERE StripeSubscriptionId = @id",
            "@id", subscriptionId);
    public ReceptionistTenant? FindTenantByStripeCustomerId(string? customerId) =>
        string.IsNullOrWhiteSpace(customerId) ? null
        : QueryOne("SELECT TOP 1 * FROM dbo.ReceptionistTenants WHERE StripeCustomerId = @id",
            "@id", customerId);

    public void SaveTenant(ReceptionistTenant tenant)
    {
        if (tenant == null) return;
        ThrowIfSqlUnavailable();
        tenant.Config ??= ReceptionistConfig.CreateDefault();
        var configJson = JsonSerializer.Serialize(tenant.Config);
        using var conn = CreateConnection(); conn.Open();
        using var cmd = new SqlCommand(@"
MERGE dbo.ReceptionistTenants AS target
USING (SELECT @TenantId AS TenantId) AS src
ON target.TenantId = src.TenantId
WHEN MATCHED THEN
    UPDATE SET
        OwnerUserId = @OwnerUserId, ApiKey = @ApiKey, TwilioNumber = @TwilioNumber,
        PlanId = @PlanId, MinutesUsed = @MinutesUsed, MinutesLimit = @MinutesLimit,
        StripeCustomerId = @StripeCustomerId, StripeSubscriptionId = @StripeSubscriptionId,
        StripePriceId = @StripePriceId, SubscriptionStatus = @SubscriptionStatus,
        CurrentPeriodEndUtc = @CurrentPeriodEndUtc, CancelAtPeriodEnd = @CancelAtPeriodEnd,
        Country = @Country, Region = @Region, PaymentFailed = @PaymentFailed,
        ApnsToken = @ApnsToken, FcmToken = @FcmToken, ConfigJson = @ConfigJson,
        PaidUntilUtc = @PaidUntilUtc, UpdatedAtUtc = SYSUTCDATETIME()
WHEN NOT MATCHED THEN
    INSERT (TenantId, OwnerUserId, ApiKey, TwilioNumber, PlanId, MinutesUsed, MinutesLimit, StripeCustomerId, StripeSubscriptionId, StripePriceId, SubscriptionStatus, CurrentPeriodEndUtc, CancelAtPeriodEnd, Country, Region, PaymentFailed, ApnsToken, FcmToken, ConfigJson, PaidUntilUtc)
    VALUES (@TenantId, @OwnerUserId, @ApiKey, @TwilioNumber, @PlanId, @MinutesUsed, @MinutesLimit, @StripeCustomerId, @StripeSubscriptionId, @StripePriceId, @SubscriptionStatus, @CurrentPeriodEndUtc, @CancelAtPeriodEnd, @Country, @Region, @PaymentFailed, @ApnsToken, @FcmToken, @ConfigJson, @PaidUntilUtc);", conn)
            { CommandTimeout = SqlCommandTimeoutSeconds };
        void P(string name, object? value) =>
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        P("@TenantId", tenant.TenantId);
        P("@OwnerUserId", tenant.OwnerUserId);
        P("@ApiKey", tenant.ApiKey);
        P("@TwilioNumber", tenant.TwilioNumber);
        P("@PlanId", tenant.PlanId ?? "free");
        P("@MinutesUsed", tenant.MinutesUsed);
        P("@MinutesLimit", tenant.MinutesLimit);
        P("@StripeCustomerId", tenant.StripeCustomerId);
        P("@StripeSubscriptionId", tenant.StripeSubscriptionId);
        P("@StripePriceId", tenant.StripePriceId);
        P("@SubscriptionStatus", tenant.SubscriptionStatus);
        P("@CurrentPeriodEndUtc", tenant.CurrentPeriodEndUtc);
        P("@CancelAtPeriodEnd", tenant.CancelAtPeriodEnd);
        P("@Country", tenant.Country);
        P("@Region", tenant.Region);
        P("@PaymentFailed", tenant.PaymentFailed);
        P("@ApnsToken", tenant.ApnsToken);
        P("@FcmToken", tenant.FcmToken);
        P("@ConfigJson", configJson);
        P("@PaidUntilUtc", tenant.PaidUntilUtc);
        cmd.ExecuteNonQuery();
    }

    // Best-effort account linkage (legacy GetAccountLinkage): never throws.
    public ReceptionistAccountLinkage GetAccountLinkage(IEnumerable<string> authenticatedIds)
    {
        var linkage = new ReceptionistAccountLinkage();
        var ids = (authenticatedIds ?? Enumerable.Empty<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList();
        foreach (var id in ids) linkage.AddOwnerId(id);
        if (ids.Count == 0) return linkage;
        try
        {
            EnsureSchema();
            if (!_sqlAvailable) return linkage;
            using var conn = CreateConnection(); conn.Open();
            QueryAccountLinkage(conn, ids, "AspNetUserDetails", new[] { "UserId", "UserName" },
                "SELECT TOP 5 UserId, UserName, UserEmail, UserPhone, StripeCustomerId, StripeSubscriptionId "
                + "FROM dbo.AspNetUserDetails WHERE UserId IN ({0}) OR UserName IN ({0}) OR UserEmail IN ({0})",
                r =>
                {
                    linkage.AddOwnerId(Get(r, "UserId"));
                    linkage.AddOwnerId(Get(r, "UserName"));
                    linkage.AddOwnerId(Get(r, "UserEmail"));
                    linkage.AddOwnerId(Get(r, "UserPhone"));
                    linkage.AddOwnerId(TenantFactory.NormalizeDigits(Get(r, "UserPhone")));
                    linkage.Email ??= Get(r, "UserEmail");
                    linkage.Phone ??= Get(r, "UserPhone");
                    if (string.IsNullOrWhiteSpace(linkage.StripeCustomerId))
                        linkage.StripeCustomerId = Get(r, "StripeCustomerId");
                    if (string.IsNullOrWhiteSpace(linkage.StripeSubscriptionId))
                        linkage.StripeSubscriptionId = Get(r, "StripeSubscriptionId");
                });
            QueryAccountLinkage(conn, ids, "AspNetUsers", new[] { "Id", "UserName" },
                "SELECT TOP 5 Id, UserName, Email, PhoneNumber "
                + "FROM dbo.AspNetUsers WHERE Id IN ({0}) OR UserName IN ({0}) OR Email IN ({0})",
                r =>
                {
                    linkage.AddOwnerId(Get(r, "Id"));
                    linkage.AddOwnerId(Get(r, "UserName"));
                    linkage.AddOwnerId(Get(r, "Email"));
                    linkage.AddOwnerId(Get(r, "PhoneNumber"));
                    linkage.AddOwnerId(TenantFactory.NormalizeDigits(Get(r, "PhoneNumber")));
                    linkage.Email ??= Get(r, "Email");
                    linkage.Phone ??= Get(r, "PhoneNumber");
                });
        }
        catch { /* linkage is an optimisation for recovery, never a gate */ }
        return linkage;
    }
    private static string? Get(Dictionary<string, string?> row, string key) =>
        row.TryGetValue(key, out var v) ? v : null;

    private static void QueryAccountLinkage(SqlConnection conn, List<string> ids, string table,
        string[] strongColumns, string sqlTemplate, Action<Dictionary<string, string?>> readRow)
    {
        try
        {
            using (var check = new SqlCommand("SELECT OBJECT_ID('dbo." + table + "', 'U')", conn)
                { CommandTimeout = SqlCommandTimeoutSeconds })
            {
                if (check.ExecuteScalar() == DBNull.Value) return;
            }
            var placeholders = string.Join(", ", ids.Select((_, i) => "@id" + i));
            var rows = new List<Dictionary<string, string?>>();
            using (var cmd = new SqlCommand(string.Format(sqlTemplate, placeholders), conn)
                { CommandTimeout = SqlCommandTimeoutSeconds })
            {
                for (var i = 0; i < ids.Count; i++)
                    cmd.Parameters.AddWithValue("@id" + i, ids[i]);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                    for (var f = 0; f < r.FieldCount; f++)
                        row[r.GetName(f)] = r.IsDBNull(f) ? null : r.GetValue(f).ToString();
                    rows.Add(row);
                }
            }
            if (rows.Count == 0) return;
            var strong = rows.Where(row => strongColumns.Any(col =>
                Get(row, col) != null
                && ids.Contains(Get(row, col)!.Trim(), StringComparer.OrdinalIgnoreCase))).ToList();
            Dictionary<string, string?>? chosen = null;
            if (strong.Count == 1) chosen = strong[0];
            else if (strong.Count == 0 && rows.Count == 1) chosen = rows[0];
            if (chosen != null) readRow(chosen);
        }
        catch { /* schema drift / missing columns: skip this table */ }
    }

    private ReceptionistTenant ReadTenant(IDataRecord r)
    {
        bool Has(string name)
        {
            for (var i = 0; i < r.FieldCount; i++)
                if (string.Equals(r.GetName(i), name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        string? S(string name) => Has(name) && r[name] != DBNull.Value ? r[name]?.ToString() : null;
        DateTime? D(string name) => Has(name) && r[name] != DBNull.Value
            ? Convert.ToDateTime(r[name]) : null;
        ReceptionistConfig? cfg = null;
        var cfgJson = S("ConfigJson");
        if (!string.IsNullOrWhiteSpace(cfgJson))
        {
            try { cfg = JsonSerializer.Deserialize<ReceptionistConfig>(cfgJson, ConfigJsonOptions); }
            catch { cfg = null; }
        }
        return new ReceptionistTenant
        {
            TenantId = S("TenantId") ?? "",
            OwnerUserId = S("OwnerUserId"),
            ApiKey = S("ApiKey") ?? "",
            TwilioNumber = S("TwilioNumber") ?? _cfg.DefaultTwilioNumber,
            PlanId = S("PlanId") ?? "free",
            MinutesUsed = Convert.ToInt32(r["MinutesUsed"]),
            MinutesLimit = Convert.ToInt32(r["MinutesLimit"]),
            StripeCustomerId = S("StripeCustomerId"),
            StripeSubscriptionId = S("StripeSubscriptionId"),
            StripePriceId = S("StripePriceId"),
            SubscriptionStatus = S("SubscriptionStatus"),
            CurrentPeriodEndUtc = D("CurrentPeriodEndUtc"),
            CancelAtPeriodEnd = Has("CancelAtPeriodEnd") && r["CancelAtPeriodEnd"] != DBNull.Value
                && Convert.ToBoolean(r["CancelAtPeriodEnd"]),
            Country = S("Country"),
            Region = S("Region"),
            PaymentFailed = Convert.ToBoolean(r["PaymentFailed"]),
            ApnsToken = S("ApnsToken"),
            FcmToken = S("FcmToken"),
            CreatedAtUtc = Convert.ToDateTime(r["CreatedAtUtc"]),
            PaidUntilUtc = D("PaidUntilUtc"),
            Config = cfg ?? ReceptionistConfig.CreateDefault()
        };
    }
}
