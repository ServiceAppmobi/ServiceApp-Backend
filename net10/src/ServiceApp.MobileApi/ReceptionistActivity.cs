using System.Collections.Concurrent;
using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
namespace ServiceApp.MobileApi;

// Stage 5B: Receptionist calls/bookings store, ported from legacy
// ReceptionistStore (main): same dbo.ReceptionistCalls /
// dbo.ReceptionistBookings tables, columns, DDL, DTO field names/order,
// ordering (newest first, limit 50) and minute billing (ceil, min 1).
// Deliberate safety divergences from legacy, visible contract unchanged:
//  - SaveCall/SaveBooking are idempotent: replaying the same call/booking
//    id updates the row instead of billing minutes / throwing a duplicate
//    key a second time.
//  - FindTenantByPhoneNumber never falls back to "most recently updated
//    tenant" (legacy SQL did, so an unknown/shared number was answered as
//    a random tenant). It matches the owner's transfer number first, then
//    a Twilio number only when exactly one tenant owns it.
//  - SQL configured but unreachable throws (callers return 503 JSON, as
//    stage 4C) instead of legacy's silent empty in-memory lists.

public class ReceptionistTranscriptLineDto
{
    [JsonPropertyName("speaker")] public string? Speaker { get; set; }
    [JsonPropertyName("role")] public string? Role { get; set; }
    [JsonPropertyName("text")] public string? Text { get; set; }
}

public class ReceptionistCallDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("service")] public string? Service { get; set; }
    [JsonPropertyName("time")] public string? Time { get; set; }
    [JsonPropertyName("dateLabel")] public string? DateLabel { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; } // answered|missed|callback
    [JsonPropertyName("phone")] public string? Phone { get; set; }
    [JsonPropertyName("duration")] public string? Duration { get; set; }
    [JsonPropertyName("summary")] public string? Summary { get; set; }
    [JsonPropertyName("calendar_note")] public string? CalendarNote { get; set; }
    [JsonPropertyName("recording_url")] public string? RecordingUrl { get; set; }
    [JsonPropertyName("transcript")] public List<ReceptionistTranscriptLineDto>? Transcript { get; set; }
}

public class ReceptionistUpdateCallStatusRequest
{
    [JsonPropertyName("status")] public string? Status { get; set; }
}

public class ReceptionistBookingDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("caller_name")] public string? CallerName { get; set; }
    [JsonPropertyName("caller_phone")] public string? CallerPhone { get; set; }
    [JsonPropertyName("caller_email")] public string? CallerEmail { get; set; }
    [JsonPropertyName("starts_at")] public string? StartsAt { get; set; }
    [JsonPropertyName("mode")] public string? Mode { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
}

public class ReceptionistVoiceOptionDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("gender")] public string? Gender { get; set; }
    [JsonPropertyName("style")] public string? Style { get; set; }
    [JsonPropertyName("languages")] public List<string>? Languages { get; set; }
}

public class ReceptionistLiveTokenResponse
{
    [JsonPropertyName("token")] public string? Token { get; set; }
    [JsonPropertyName("model")] public string? Model { get; set; }
    [JsonPropertyName("voice_name")] public string? VoiceName { get; set; }
    [JsonPropertyName("voice_language")] public string? VoiceLanguage { get; set; }
    [JsonPropertyName("websocket_url")] public string? WebSocketUrl { get; set; }
    [JsonPropertyName("system_instruction")] public string? SystemInstruction { get; set; }
    [JsonPropertyName("expires_at")] public string? ExpiresAt { get; set; }
}

public class ReceptionistVoicePreviewRequest
{
    [JsonPropertyName("voice_name")] public string? VoiceName { get; set; }
    [JsonPropertyName("language")] public string? Language { get; set; }
    [JsonPropertyName("text")] public string? Text { get; set; }
}

public interface IReceptionistActivityRepository
{
    List<ReceptionistCallDto> ListCalls(string tenantId, int limit = 50);
    bool UpdateCallStatus(string tenantId, string callId, string? status);
    void SaveCall(string tenantId, ReceptionistCallDto call, int durationSeconds);
    List<ReceptionistBookingDto> ListBookings(string tenantId, int limit = 50);
    ReceptionistBookingDto SaveBooking(string tenantId, ReceptionistBookingDto booking);
    bool HasCallSince(string tenantId, DateTime sinceUtc);
    int PruneOldCalls(int retentionDays = 90);
    ReceptionistTenant? FindTenantByPhoneNumber(string? phoneNumber);
}

public static class ReceptionistActivityUtil
{
    // Legacy UpdateCallStatus normalisation.
    public static string NormalizeCallStatus(string? status)
    {
        var n = (status ?? "answered").Trim().ToLowerInvariant();
        return n is "answered" or "missed" or "callback" ? n : "answered";
    }
    public static int BilledMinutes(int durationSeconds) =>
        durationSeconds > 0 ? Math.Max(1, (int)Math.Ceiling(durationSeconds / 60.0)) : 0;

    // Shared phone-match rule (SQL + in-memory): owner transfer number
    // first (the ForwardedFrom of a forwarded call), then a Twilio number
    // owned by exactly one tenant. Ambiguous shared numbers match nobody.
    public static ReceptionistTenant? MatchTenantByPhone(
        IEnumerable<ReceptionistTenant> tenantsNewestFirst, string? phoneNumber)
    {
        var normalized = TenantFactory.NormalizeDigits(phoneNumber);
        if (normalized.Length == 0) return null;
        var tenants = tenantsNewestFirst.ToList();
        var byTransfer = tenants.FirstOrDefault(t => t.Config != null
            && TenantFactory.NormalizeDigits(t.Config.TransferNumber) == normalized);
        if (byTransfer != null) return byTransfer;
        var byTwilio = tenants.Where(t =>
            TenantFactory.NormalizeDigits(t.TwilioNumber) == normalized).ToList();
        return byTwilio.Count == 1 ? byTwilio[0] : null;
    }
}

// In-memory only when DefaultConnection is absent (dev/tests), as legacy.
public class InMemoryReceptionistActivityRepository : IReceptionistActivityRepository
{
    private readonly ITenantRepository _tenants;
    private readonly Func<IEnumerable<ReceptionistTenant>> _allTenants;
    private readonly ConcurrentDictionary<string, List<ReceptionistCallDto>> _calls =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, List<ReceptionistBookingDto>> _bookings =
        new(StringComparer.OrdinalIgnoreCase);

    public InMemoryReceptionistActivityRepository(ITenantRepository tenants,
        Func<IEnumerable<ReceptionistTenant>>? allTenants = null)
    {
        _tenants = tenants;
        _allTenants = allTenants ?? (() => Enumerable.Empty<ReceptionistTenant>());
    }

    public List<ReceptionistCallDto> ListCalls(string tenantId, int limit = 50)
    {
        if (!_calls.TryGetValue(tenantId, out var list)) return new();
        lock (list) return list.Take(limit).ToList();
    }
    public bool UpdateCallStatus(string tenantId, string callId, string? status)
    {
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(callId)) return false;
        if (!_calls.TryGetValue(tenantId, out var list)) return false;
        lock (list)
        {
            var found = list.FirstOrDefault(c => c.Id == callId);
            if (found == null) return false;
            found.Status = ReceptionistActivityUtil.NormalizeCallStatus(status);
            return true;
        }
    }
    public void SaveCall(string tenantId, ReceptionistCallDto call, int durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(tenantId) || call == null) return;
        if (string.IsNullOrWhiteSpace(call.Id)) call.Id = Guid.NewGuid().ToString("D");
        var list = _calls.GetOrAdd(tenantId, _ => new List<ReceptionistCallDto>());
        bool isNew;
        lock (list)
        {
            isNew = list.All(c => c.Id != call.Id);
            list.RemoveAll(c => c.Id == call.Id);
            list.Insert(0, call);
        }
        if (isNew) BillMinutes(tenantId, durationSeconds);
    }
    private void BillMinutes(string tenantId, int durationSeconds)
    {
        var billed = ReceptionistActivityUtil.BilledMinutes(durationSeconds);
        if (billed == 0) return;
        var tenant = _tenants.GetTenant(tenantId);
        if (tenant == null) return;
        tenant.MinutesUsed += billed;
        _tenants.SaveTenant(tenant);
    }
    public List<ReceptionistBookingDto> ListBookings(string tenantId, int limit = 50)
    {
        if (!_bookings.TryGetValue(tenantId, out var list)) return new();
        lock (list) return list.Take(limit).ToList();
    }
    public ReceptionistBookingDto SaveBooking(string tenantId, ReceptionistBookingDto booking)
    {
        if (string.IsNullOrWhiteSpace(booking.Id)) booking.Id = Guid.NewGuid().ToString("D");
        if (string.IsNullOrWhiteSpace(booking.Mode)) booking.Mode = "ai_phone";
        if (string.IsNullOrWhiteSpace(booking.Status)) booking.Status = "confirmed";
        var list = _bookings.GetOrAdd(tenantId, _ => new List<ReceptionistBookingDto>());
        lock (list)
        {
            list.RemoveAll(b => b.Id == booking.Id);
            list.Insert(0, booking);
        }
        return booking;
    }
    public bool HasCallSince(string tenantId, DateTime sinceUtc)
    {
        if (!_calls.TryGetValue(tenantId, out var list)) return false;
        lock (list) return list.Any(c =>
            DateTime.TryParse(c.Time, out var dt) && dt.ToUniversalTime() >= sinceUtc);
    }
    public int PruneOldCalls(int retentionDays = 90)
    {
        if (retentionDays < 7) return 0;
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);
        var removed = 0;
        foreach (var list in _calls.Values)
            lock (list) removed += list.RemoveAll(c =>
                DateTime.TryParse(c.Time, out var dt) && dt.ToUniversalTime() < cutoff);
        return removed;
    }
    public ReceptionistTenant? FindTenantByPhoneNumber(string? phoneNumber) =>
        ReceptionistActivityUtil.MatchTenantByPhone(_allTenants(), phoneNumber);
}

// SQL store: same DefaultConnection and legacy DDL for the calls/bookings
// tables (tenant table DDL stays in TenantSql.cs). Bounded timeouts match
// the tenant store (5s connect / 8s command).
public class SqlReceptionistActivityRepository : IReceptionistActivityRepository
{
    private readonly LegacyConfig _cfg;
    private readonly ITenantRepository _tenants;
    private readonly object _schemaLock = new();
    private bool _schemaEnsured;
    private bool _sqlAvailable;
    private DateTime _lastSchemaAttemptUtc = DateTime.MinValue;
    private const int SqlConnectTimeoutSeconds = 5;
    private const int SqlCommandTimeoutSeconds = 8;
    private static readonly TimeSpan SchemaRetryInterval = TimeSpan.FromSeconds(60);
    private static readonly JsonSerializerOptions TranscriptJsonOptions = new()
        { PropertyNameCaseInsensitive = true };

    public SqlReceptionistActivityRepository(LegacyConfig cfg, ITenantRepository tenants)
    { _cfg = cfg; _tenants = tenants; }

    private SqlConnection CreateConnection()
    {
        var raw = _cfg.DefaultConnection
            ?? throw new InvalidOperationException("Receptionist store temporarily unavailable.");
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
                using var cmd = new SqlCommand(ActivityDdl, conn)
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

    // Legacy ReceptionistStore DDL for calls/bookings, unchanged.
    private const string ActivityDdl = @"
IF OBJECT_ID('dbo.ReceptionistCalls', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ReceptionistCalls (
        CallId NVARCHAR(64) NOT NULL PRIMARY KEY,
        TenantId NVARCHAR(64) NOT NULL,
        CallerName NVARCHAR(128) NOT NULL,
        CallerPhone NVARCHAR(64) NULL,
        ServiceName NVARCHAR(256) NULL,
        StartedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        DateLabel NVARCHAR(128) NULL,
        Status NVARCHAR(32) NOT NULL DEFAULT 'answered',
        DurationSeconds INT NOT NULL DEFAULT 0,
        Summary NVARCHAR(MAX) NULL,
        CalendarNote NVARCHAR(512) NULL,
        RecordingUrl NVARCHAR(512) NULL,
        TranscriptJson NVARCHAR(MAX) NULL
    );
    CREATE INDEX IX_ReceptionistCalls_Tenant ON dbo.ReceptionistCalls(TenantId, StartedAtUtc DESC);
END
IF OBJECT_ID('dbo.ReceptionistBookings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ReceptionistBookings (
        BookingId NVARCHAR(64) NOT NULL PRIMARY KEY,
        TenantId NVARCHAR(64) NOT NULL,
        CallerName NVARCHAR(128) NOT NULL,
        CallerPhone NVARCHAR(64) NOT NULL,
        CallerEmail NVARCHAR(128) NULL,
        StartsAtIso NVARCHAR(64) NOT NULL,
        Mode NVARCHAR(32) NOT NULL DEFAULT 'ai_phone',
        Status NVARCHAR(32) NOT NULL DEFAULT 'confirmed',
        Notes NVARCHAR(MAX) NULL,
        CreatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_ReceptionistBookings_Tenant ON dbo.ReceptionistBookings(TenantId, CreatedAtUtc DESC);
END";

    private static SqlCommand Cmd(SqlConnection conn, string sql)
    {
        var cmd = new SqlCommand(sql, conn) { CommandTimeout = SqlCommandTimeoutSeconds };
        return cmd;
    }
    private static void P(SqlCommand cmd, string name, object? value) =>
        cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
    private static string? S(IDataRecord r, string name) =>
        r[name] == DBNull.Value ? null : r[name]?.ToString();

    public List<ReceptionistCallDto> ListCalls(string tenantId, int limit = 50)
    {
        ThrowIfSqlUnavailable();
        var result = new List<ReceptionistCallDto>();
        using var conn = CreateConnection(); conn.Open();
        using var cmd = Cmd(conn,
            "SELECT TOP (@lim) * FROM dbo.ReceptionistCalls WHERE TenantId = @tid ORDER BY StartedAtUtc DESC");
        P(cmd, "@lim", limit); P(cmd, "@tid", tenantId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var startedUtc = r.GetDateTime(r.GetOrdinal("StartedAtUtc"));
            var durSec = r.GetInt32(r.GetOrdinal("DurationSeconds"));
            List<ReceptionistTranscriptLineDto>? lines = null;
            var transcriptStr = S(r, "TranscriptJson");
            if (!string.IsNullOrWhiteSpace(transcriptStr))
            {
                try
                {
                    lines = JsonSerializer.Deserialize<List<ReceptionistTranscriptLineDto>>(
                        transcriptStr, TranscriptJsonOptions);
                }
                catch { lines = null; }
            }
            result.Add(new ReceptionistCallDto
            {
                Id = S(r, "CallId"),
                Name = S(r, "CallerName") ?? "Caller",
                Phone = S(r, "CallerPhone"),
                Service = S(r, "ServiceName") ?? "General inquiry",
                Time = startedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                DateLabel = S(r, "DateLabel") ?? startedUtc.ToString("dd/MM HH:mm"),
                Status = S(r, "Status") ?? "answered",
                Duration = string.Format("{0:00}:{1:00}", durSec / 60, durSec % 60),
                Summary = S(r, "Summary"),
                CalendarNote = S(r, "CalendarNote"),
                RecordingUrl = S(r, "RecordingUrl"),
                Transcript = lines
            });
        }
        return result;
    }

    public bool UpdateCallStatus(string tenantId, string callId, string? status)
    {
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(callId)) return false;
        ThrowIfSqlUnavailable();
        using var conn = CreateConnection(); conn.Open();
        using var cmd = Cmd(conn,
            "UPDATE dbo.ReceptionistCalls SET Status = @st WHERE TenantId = @tid AND CallId = @cid");
        P(cmd, "@st", ReceptionistActivityUtil.NormalizeCallStatus(status));
        P(cmd, "@tid", tenantId); P(cmd, "@cid", callId);
        return cmd.ExecuteNonQuery() > 0;
    }

    public void SaveCall(string tenantId, ReceptionistCallDto call, int durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(tenantId) || call == null) return;
        ThrowIfSqlUnavailable();
        if (string.IsNullOrWhiteSpace(call.Id)) call.Id = Guid.NewGuid().ToString("D");
        var transcriptJson = call.Transcript != null
            ? JsonSerializer.Serialize(call.Transcript) : null;
        bool inserted;
        using (var conn = CreateConnection())
        {
            conn.Open();
            using var cmd = Cmd(conn, @"
MERGE dbo.ReceptionistCalls AS target
USING (SELECT @CallId AS CallId) AS src
ON target.CallId = src.CallId
WHEN MATCHED THEN
    UPDATE SET
        CallerName = @CallerName,
        CallerPhone = @CallerPhone,
        ServiceName = @ServiceName,
        DateLabel = @DateLabel,
        Status = @Status,
        DurationSeconds = @DurationSeconds,
        Summary = @Summary,
        CalendarNote = @CalendarNote,
        RecordingUrl = @RecordingUrl,
        TranscriptJson = @TranscriptJson
WHEN NOT MATCHED THEN
    INSERT (CallId, TenantId, CallerName, CallerPhone, ServiceName, DateLabel, Status, DurationSeconds, Summary, CalendarNote, RecordingUrl, TranscriptJson)
    VALUES (@CallId, @TenantId, @CallerName, @CallerPhone, @ServiceName, @DateLabel, @Status, @DurationSeconds, @Summary, @CalendarNote, @RecordingUrl, @TranscriptJson)
OUTPUT $action;");
            P(cmd, "@CallId", call.Id);
            P(cmd, "@TenantId", tenantId);
            P(cmd, "@CallerName", call.Name ?? "Caller");
            P(cmd, "@CallerPhone", call.Phone);
            P(cmd, "@ServiceName", call.Service);
            P(cmd, "@DateLabel", call.DateLabel);
            P(cmd, "@Status", call.Status ?? "answered");
            P(cmd, "@DurationSeconds", durationSeconds);
            P(cmd, "@Summary", call.Summary);
            P(cmd, "@CalendarNote", call.CalendarNote);
            P(cmd, "@RecordingUrl", call.RecordingUrl);
            P(cmd, "@TranscriptJson", transcriptJson);
            inserted = string.Equals(cmd.ExecuteScalar()?.ToString(), "INSERT",
                StringComparison.OrdinalIgnoreCase);
        }
        // Bill only on first insert: a replayed save must not charge twice.
        var billed = ReceptionistActivityUtil.BilledMinutes(durationSeconds);
        if (inserted && billed > 0)
        {
            var tenant = _tenants.GetTenant(tenantId);
            if (tenant != null)
            {
                tenant.MinutesUsed += billed;
                _tenants.SaveTenant(tenant);
            }
        }
    }

    public List<ReceptionistBookingDto> ListBookings(string tenantId, int limit = 50)
    {
        ThrowIfSqlUnavailable();
        var result = new List<ReceptionistBookingDto>();
        using var conn = CreateConnection(); conn.Open();
        using var cmd = Cmd(conn,
            "SELECT TOP (@lim) * FROM dbo.ReceptionistBookings WHERE TenantId = @tid ORDER BY CreatedAtUtc DESC");
        P(cmd, "@lim", limit); P(cmd, "@tid", tenantId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            result.Add(new ReceptionistBookingDto
            {
                Id = S(r, "BookingId"),
                CallerName = S(r, "CallerName") ?? "Client",
                CallerPhone = S(r, "CallerPhone") ?? "",
                CallerEmail = S(r, "CallerEmail"),
                StartsAt = S(r, "StartsAtIso") ?? "",
                Mode = S(r, "Mode") ?? "ai_phone",
                Status = S(r, "Status") ?? "confirmed",
                Notes = S(r, "Notes")
            });
        }
        return result;
    }

    public ReceptionistBookingDto SaveBooking(string tenantId, ReceptionistBookingDto booking)
    {
        ThrowIfSqlUnavailable();
        if (string.IsNullOrWhiteSpace(booking.Id)) booking.Id = Guid.NewGuid().ToString("D");
        if (string.IsNullOrWhiteSpace(booking.Mode)) booking.Mode = "ai_phone";
        if (string.IsNullOrWhiteSpace(booking.Status)) booking.Status = "confirmed";
        using var conn = CreateConnection(); conn.Open();
        using var cmd = Cmd(conn, @"
MERGE dbo.ReceptionistBookings AS target
USING (SELECT @BookingId AS BookingId) AS src
ON target.BookingId = src.BookingId
WHEN MATCHED THEN
    UPDATE SET
        CallerName = @CallerName,
        CallerPhone = @CallerPhone,
        CallerEmail = @CallerEmail,
        StartsAtIso = @StartsAtIso,
        Mode = @Mode,
        Status = @Status,
        Notes = @Notes
WHEN NOT MATCHED THEN
    INSERT (BookingId, TenantId, CallerName, CallerPhone, CallerEmail, StartsAtIso, Mode, Status, Notes)
    VALUES (@BookingId, @TenantId, @CallerName, @CallerPhone, @CallerEmail, @StartsAtIso, @Mode, @Status, @Notes);");
        P(cmd, "@BookingId", booking.Id);
        P(cmd, "@TenantId", tenantId);
        P(cmd, "@CallerName", booking.CallerName ?? "Client");
        P(cmd, "@CallerPhone", booking.CallerPhone ?? "");
        P(cmd, "@CallerEmail", booking.CallerEmail);
        P(cmd, "@StartsAtIso", booking.StartsAt
            ?? DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-ddTHH:mm:ssZ"));
        P(cmd, "@Mode", booking.Mode);
        P(cmd, "@Status", booking.Status);
        P(cmd, "@Notes", booking.Notes);
        cmd.ExecuteNonQuery();
        return booking;
    }

    public bool HasCallSince(string tenantId, DateTime sinceUtc)
    {
        ThrowIfSqlUnavailable();
        using var conn = CreateConnection(); conn.Open();
        using var cmd = Cmd(conn,
            "SELECT COUNT(1) FROM dbo.ReceptionistCalls WHERE TenantId = @tid AND StartedAtUtc >= @since");
        P(cmd, "@tid", tenantId); P(cmd, "@since", sinceUtc);
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    // Legacy retention prune (SQL Express size guard); best-effort.
    public int PruneOldCalls(int retentionDays = 90)
    {
        if (retentionDays < 7) return 0;
        try
        {
            ThrowIfSqlUnavailable();
            using var conn = CreateConnection(); conn.Open();
            using var cmd = Cmd(conn,
                "DELETE FROM dbo.ReceptionistCalls WHERE StartedAtUtc < DATEADD(day, -@days, SYSUTCDATETIME())");
            P(cmd, "@days", retentionDays);
            return cmd.ExecuteNonQuery();
        }
        catch { return 0; }
    }

    public ReceptionistTenant? FindTenantByPhoneNumber(string? phoneNumber)
    {
        if (TenantFactory.NormalizeDigits(phoneNumber).Length == 0) return null;
        ThrowIfSqlUnavailable();
        // Tenant count is small; matching transfer numbers requires the
        // config JSON, so scan ids/numbers/configs newest-first and load
        // only the chosen tenant in full. No "most recent tenant" fallback.
        var candidates = new List<ReceptionistTenant>();
        using (var conn = CreateConnection())
        {
            conn.Open();
            using var cmd = Cmd(conn,
                "SELECT TenantId, TwilioNumber, ConfigJson FROM dbo.ReceptionistTenants ORDER BY UpdatedAtUtc DESC");
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                ReceptionistConfig? cfg = null;
                var cfgJson = S(r, "ConfigJson");
                if (!string.IsNullOrWhiteSpace(cfgJson))
                {
                    try
                    {
                        cfg = JsonSerializer.Deserialize<ReceptionistConfig>(
                            cfgJson, TranscriptJsonOptions);
                    }
                    catch { cfg = null; }
                }
                candidates.Add(new ReceptionistTenant
                {
                    TenantId = S(r, "TenantId") ?? "",
                    TwilioNumber = S(r, "TwilioNumber"),
                    Config = cfg ?? ReceptionistConfig.CreateDefault()
                });
            }
        }
        var match = ReceptionistActivityUtil.MatchTenantByPhone(candidates, phoneNumber);
        return match == null ? null : _tenants.GetTenant(match.TenantId);
    }
}
