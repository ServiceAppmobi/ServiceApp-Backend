using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using Newtonsoft.Json;
using NLog;

namespace RoyalApps.Areas.api.Receptionist
{
    /// <summary>
    /// SQL Server-backed store for AI Receptionist tenants, configs, calls, and bookings.
    /// Automatically creates tables in DefaultConnection on first access and falls back to
    /// thread-safe in-memory storage if SQL is unavailable in local dev.
    /// </summary>
    public sealed class ReceptionistStore
    {
        private static readonly Logger Log = LogManager.GetCurrentClassLogger();
        public static readonly ReceptionistStore Instance = new ReceptionistStore();

        private readonly object _schemaLock = new object();
        private bool _schemaEnsured;
        private bool _sqlAvailable;

        // Thread-safe fallback cache when SQL connection is not configured (e.g. local dev)
        private readonly ConcurrentDictionary<string, ReceptionistTenantRecord> _memTenants =
            new ConcurrentDictionary<string, ReceptionistTenantRecord>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, List<ReceptionistCallDto>> _memCalls =
            new ConcurrentDictionary<string, List<ReceptionistCallDto>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, List<ReceptionistBookingDto>> _memBookings =
            new ConcurrentDictionary<string, List<ReceptionistBookingDto>>(StringComparer.OrdinalIgnoreCase);

        public static readonly List<ReceptionistPlanDto> Plans = new List<ReceptionistPlanDto>
        {
            new ReceptionistPlanDto { Id = "starter", Name = "Starter", PriceBrl = 99, Minutes = 120 },
            new ReceptionistPlanDto { Id = "pro", Name = "Pro", PriceBrl = 199, Minutes = 400 },
            new ReceptionistPlanDto { Id = "business", Name = "Business", PriceBrl = 399, Minutes = 1200 }
        };

        public static readonly List<ReceptionistVoiceOptionDto> CuratedVoices = new List<ReceptionistVoiceOptionDto>
        {
            new ReceptionistVoiceOptionDto { Id = "Aoede", Name = "Sofia (Aoede) — Warm & Natural", Gender = "female", Style = "warm", Languages = new List<string> { "pt-BR", "es-ES", "en-US", "pl-PL" } },
            new ReceptionistVoiceOptionDto { Id = "Kore", Name = "Clara (Kore) — Clear & Professional", Gender = "female", Style = "professional", Languages = new List<string> { "pt-BR", "es-ES", "en-US", "pl-PL" } },
            new ReceptionistVoiceOptionDto { Id = "Leda", Name = "Elena (Leda) — Friendly & Energetic", Gender = "female", Style = "friendly", Languages = new List<string> { "pt-BR", "es-ES", "en-US", "pl-PL" } },
            new ReceptionistVoiceOptionDto { Id = "Zephyr", Name = "Maya (Zephyr) — Calm & Empathetic", Gender = "female", Style = "calm", Languages = new List<string> { "pt-BR", "es-ES", "en-US", "pl-PL" } },
            new ReceptionistVoiceOptionDto { Id = "Puck", Name = "Lucas (Puck) — Upbeat & Conversational", Gender = "male", Style = "friendly", Languages = new List<string> { "pt-BR", "es-ES", "en-US", "pl-PL" } },
            new ReceptionistVoiceOptionDto { Id = "Charon", Name = "Mateo (Charon) — Deep & Confident", Gender = "male", Style = "professional", Languages = new List<string> { "pt-BR", "es-ES", "en-US", "pl-PL" } },
            new ReceptionistVoiceOptionDto { Id = "Fenrir", Name = "Rafael (Fenrir) — Direct & Steady", Gender = "male", Style = "calm", Languages = new List<string> { "pt-BR", "es-ES", "en-US", "pl-PL" } }
        };

        private ReceptionistStore() { }

        private string GetConnectionString()
        {
            var cs = ConfigurationManager.ConnectionStrings["DefaultConnection"];
            if (cs == null || string.IsNullOrWhiteSpace(cs.ConnectionString) || cs.ConnectionString.Contains("__SQL_CONNECTION_STRING__"))
                return null;
            return cs.ConnectionString;
        }

        public static string DefaultTwilioNumber()
        {
            var num = ConfigurationManager.AppSettings["TwilioPhoneNumber"];
            return string.IsNullOrWhiteSpace(num) ? "+19546338254" : num.Trim();
        }

        private void EnsureSchema()
        {
            if (_schemaEnsured) return;
            lock (_schemaLock)
            {
                if (_schemaEnsured) return;
                var connStr = GetConnectionString();
                if (string.IsNullOrEmpty(connStr))
                {
                    _sqlAvailable = false;
                    _schemaEnsured = true;
                    return;
                }

                try
                {
                    using (var conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        var ddl = @"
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
                        using (var cmd = new SqlCommand(ddl, conn))
                        {
                            cmd.ExecuteNonQuery();
                        }
                    }
                    _sqlAvailable = true;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "ReceptionistStore: SQL schema initialization failed; falling back to in-memory store.");
                    _sqlAvailable = false;
                }
                finally
                {
                    _schemaEnsured = true;
                }
            }
        }

        public ReceptionistTenantRecord ProvisionOrGetByOwner(string ownerUserId, string businessName, string ownerName, string phone, string language)
        {
            EnsureSchema();
            if (!string.IsNullOrWhiteSpace(ownerUserId))
            {
                var existing = GetTenantByOwner(ownerUserId);
                if (existing != null) return existing;
            }

            var cfg = ReceptionistConfigDto.CreateDefault();
            if (!string.IsNullOrWhiteSpace(businessName)) cfg.BusinessName = businessName.Trim();
            if (!string.IsNullOrWhiteSpace(ownerName)) cfg.OwnerName = ownerName.Trim();
            if (!string.IsNullOrWhiteSpace(phone)) cfg.TransferNumber = phone.Trim();
            if (!string.IsNullOrWhiteSpace(language)) cfg.VoiceLanguage = NormalizeBcp47(language);

            var record = new ReceptionistTenantRecord
            {
                TenantId = Guid.NewGuid().ToString("D"),
                OwnerUserId = ownerUserId,
                ApiKey = Guid.NewGuid().ToString("N"),
                TwilioNumber = DefaultTwilioNumber(),
                PlanId = "free",
                MinutesUsed = 0,
                MinutesLimit = 15,
                PaymentFailed = false,
                CreatedAtUtc = DateTime.UtcNow,
                Config = cfg
            };

            SaveTenant(record);
            return record;
        }

        public ReceptionistTenantRecord GetTenant(string tenantId)
        {
            if (string.IsNullOrWhiteSpace(tenantId)) return null;
            EnsureSchema();

            if (!_sqlAvailable)
            {
                ReceptionistTenantRecord mem;
                return _memTenants.TryGetValue(tenantId, out mem) ? mem : null;
            }

            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT TOP 1 * FROM dbo.ReceptionistTenants WHERE TenantId = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", tenantId);
                    using (var r = cmd.ExecuteReader())
                    {
                        return r.Read() ? ReadTenant(r) : null;
                    }
                }
            }
        }

        public ReceptionistTenantRecord GetTenantByOwner(string ownerUserId)
        {
            if (string.IsNullOrWhiteSpace(ownerUserId)) return null;
            EnsureSchema();

            if (!_sqlAvailable)
            {
                return _memTenants.Values.FirstOrDefault(t => string.Equals(t.OwnerUserId, ownerUserId, StringComparison.OrdinalIgnoreCase));
            }

            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT TOP 1 * FROM dbo.ReceptionistTenants WHERE OwnerUserId = @owner ORDER BY CreatedAtUtc ASC", conn))
                {
                    cmd.Parameters.AddWithValue("@owner", ownerUserId);
                    using (var r = cmd.ExecuteReader())
                    {
                        return r.Read() ? ReadTenant(r) : null;
                    }
                }
            }
        }

        public ReceptionistTenantRecord FindTenantByPhoneNumber(string phoneNumber)
        {
            EnsureSchema();
            var raw = (phoneNumber ?? "").Trim();
            var normalized = NormalizeDigits(raw);

            if (!_sqlAvailable)
            {
                var exact = _memTenants.Values.FirstOrDefault(t =>
                    NormalizeDigits(t.TwilioNumber) == normalized ||
                    (t.Config != null && NormalizeDigits(t.Config.TransferNumber) == normalized));
                return exact ?? _memTenants.Values.FirstOrDefault();
            }

            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                // Fast indexed lookup by TwilioNumber (avoids full-table scan and JSON deserialization)
                if (!string.IsNullOrEmpty(raw))
                {
                    using (var cmd = new SqlCommand(
                        "SELECT TOP 1 * FROM dbo.ReceptionistTenants WHERE TwilioNumber = @raw OR TwilioNumber = @plus ORDER BY UpdatedAtUtc DESC", conn))
                    {
                        cmd.Parameters.AddWithValue("@raw", raw);
                        cmd.Parameters.AddWithValue("@plus", "+" + normalized);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read()) return ReadTenant(r);
                        }
                    }
                }

                // Fallback: most recently updated tenant
                using (var fallbackCmd = new SqlCommand("SELECT TOP 1 * FROM dbo.ReceptionistTenants ORDER BY UpdatedAtUtc DESC", conn))
                using (var r = fallbackCmd.ExecuteReader())
                {
                    return r.Read() ? ReadTenant(r) : null;
                }
            }
        }

        /// <summary>
        /// Prunes call transcripts older than retentionDays to keep SQL Express (izarzadcaprod2) well within its 10 GB limit.
        /// </summary>
        public int PruneOldCalls(int retentionDays = 90)
        {
            EnsureSchema();
            if (!_sqlAvailable || retentionDays < 7) return 0;
            try
            {
                using (var conn = new SqlConnection(GetConnectionString()))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand("DELETE FROM dbo.ReceptionistCalls WHERE StartedAtUtc < DATEADD(day, -@days, SYSUTCDATETIME())", conn))
                    {
                        cmd.Parameters.AddWithValue("@days", retentionDays);
                        return cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn(ex, "ReceptionistStore: PruneOldCalls failed.");
                return 0;
            }
        }

        public void SaveTenant(ReceptionistTenantRecord tenant)
        {
            if (tenant == null) return;
            EnsureSchema();
            if (tenant.Config == null) tenant.Config = ReceptionistConfigDto.CreateDefault();
            var configJson = JsonConvert.SerializeObject(tenant.Config);

            if (!_sqlAvailable)
            {
                _memTenants[tenant.TenantId] = tenant;
                return;
            }

            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                var sql = @"
MERGE dbo.ReceptionistTenants AS target
USING (SELECT @TenantId AS TenantId) AS src
ON target.TenantId = src.TenantId
WHEN MATCHED THEN
    UPDATE SET
        OwnerUserId = @OwnerUserId,
        ApiKey = @ApiKey,
        TwilioNumber = @TwilioNumber,
        PlanId = @PlanId,
        MinutesUsed = @MinutesUsed,
        MinutesLimit = @MinutesLimit,
        StripeCustomerId = @StripeCustomerId,
        StripeSubscriptionId = @StripeSubscriptionId,
        PaymentFailed = @PaymentFailed,
        ApnsToken = @ApnsToken,
        FcmToken = @FcmToken,
        ConfigJson = @ConfigJson,
        PaidUntilUtc = @PaidUntilUtc,
        UpdatedAtUtc = SYSUTCDATETIME()
WHEN NOT MATCHED THEN
    INSERT (TenantId, OwnerUserId, ApiKey, TwilioNumber, PlanId, MinutesUsed, MinutesLimit, StripeCustomerId, StripeSubscriptionId, PaymentFailed, ApnsToken, FcmToken, ConfigJson, PaidUntilUtc)
    VALUES (@TenantId, @OwnerUserId, @ApiKey, @TwilioNumber, @PlanId, @MinutesUsed, @MinutesLimit, @StripeCustomerId, @StripeSubscriptionId, @PaymentFailed, @ApnsToken, @FcmToken, @ConfigJson, @PaidUntilUtc);";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@TenantId", tenant.TenantId);
                    cmd.Parameters.AddWithValue("@OwnerUserId", (object)tenant.OwnerUserId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ApiKey", tenant.ApiKey);
                    cmd.Parameters.AddWithValue("@TwilioNumber", (object)tenant.TwilioNumber ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@PlanId", tenant.PlanId ?? "free");
                    cmd.Parameters.AddWithValue("@MinutesUsed", tenant.MinutesUsed);
                    cmd.Parameters.AddWithValue("@MinutesLimit", tenant.MinutesLimit);
                    cmd.Parameters.AddWithValue("@StripeCustomerId", (object)tenant.StripeCustomerId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@StripeSubscriptionId", (object)tenant.StripeSubscriptionId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@PaymentFailed", tenant.PaymentFailed);
                    cmd.Parameters.AddWithValue("@ApnsToken", (object)tenant.ApnsToken ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@FcmToken", (object)tenant.FcmToken ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ConfigJson", configJson);
                    cmd.Parameters.AddWithValue("@PaidUntilUtc", (object)tenant.PaidUntilUtc ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void SaveCall(string tenantId, ReceptionistCallDto call, int durationSeconds)
        {
            if (string.IsNullOrWhiteSpace(tenantId) || call == null) return;
            EnsureSchema();
            if (string.IsNullOrWhiteSpace(call.Id)) call.Id = Guid.NewGuid().ToString("D");

            var tenant = GetTenant(tenantId);
            if (tenant != null && durationSeconds > 0)
            {
                var billedMinutes = Math.Max(1, (int)Math.Ceiling(durationSeconds / 60.0));
                tenant.MinutesUsed += billedMinutes;
                SaveTenant(tenant);
            }

            if (!_sqlAvailable)
            {
                var list = _memCalls.GetOrAdd(tenantId, _ => new List<ReceptionistCallDto>());
                lock (list)
                {
                    list.RemoveAll(c => c.Id == call.Id);
                    list.Insert(0, call);
                }
                return;
            }

            var transcriptJson = call.Transcript != null ? JsonConvert.SerializeObject(call.Transcript) : null;
            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                var sql = @"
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
    VALUES (@CallId, @TenantId, @CallerName, @CallerPhone, @ServiceName, @DateLabel, @Status, @DurationSeconds, @Summary, @CalendarNote, @RecordingUrl, @TranscriptJson);";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@CallId", call.Id);
                    cmd.Parameters.AddWithValue("@TenantId", tenantId);
                    cmd.Parameters.AddWithValue("@CallerName", call.Name ?? "Caller");
                    cmd.Parameters.AddWithValue("@CallerPhone", (object)call.Phone ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ServiceName", (object)call.Service ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@DateLabel", (object)call.DateLabel ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Status", call.Status ?? "answered");
                    cmd.Parameters.AddWithValue("@DurationSeconds", durationSeconds);
                    cmd.Parameters.AddWithValue("@Summary", (object)call.Summary ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@CalendarNote", (object)call.CalendarNote ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@RecordingUrl", (object)call.RecordingUrl ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@TranscriptJson", (object)transcriptJson ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public bool UpdateCallStatus(string tenantId, string callId, string status)
        {
            if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(callId)) return false;
            EnsureSchema();
            var normalized = (status ?? "answered").Trim().ToLowerInvariant();
            if (normalized != "answered" && normalized != "missed" && normalized != "callback")
                normalized = "answered";

            if (!_sqlAvailable)
            {
                List<ReceptionistCallDto> list;
                if (_memCalls.TryGetValue(tenantId, out list))
                {
                    lock (list)
                    {
                        var found = list.FirstOrDefault(c => c.Id == callId);
                        if (found == null) return false;
                        found.Status = normalized;
                        return true;
                    }
                }
                return false;
            }

            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                using (var cmd = new SqlCommand("UPDATE dbo.ReceptionistCalls SET Status = @st WHERE TenantId = @tid AND CallId = @cid", conn))
                {
                    cmd.Parameters.AddWithValue("@st", normalized);
                    cmd.Parameters.AddWithValue("@tid", tenantId);
                    cmd.Parameters.AddWithValue("@cid", callId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public List<ReceptionistCallDto> ListCalls(string tenantId, int limit = 50)
        {
            EnsureSchema();
            if (!_sqlAvailable)
            {
                List<ReceptionistCallDto> list;
                if (_memCalls.TryGetValue(tenantId, out list))
                {
                    lock (list) { return list.Take(limit).ToList(); }
                }
                return new List<ReceptionistCallDto>();
            }

            var result = new List<ReceptionistCallDto>();
            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT TOP (@lim) * FROM dbo.ReceptionistCalls WHERE TenantId = @tid ORDER BY StartedAtUtc DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@lim", limit);
                    cmd.Parameters.AddWithValue("@tid", tenantId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var startedUtc = r.GetDateTime(r.GetOrdinal("StartedAtUtc"));
                            var durSec = r.GetInt32(r.GetOrdinal("DurationSeconds"));
                            var transcriptStr = r["TranscriptJson"] as string;
                            List<ReceptionistTranscriptLineDto> lines = null;
                            if (!string.IsNullOrWhiteSpace(transcriptStr))
                            {
                                try { lines = JsonConvert.DeserializeObject<List<ReceptionistTranscriptLineDto>>(transcriptStr); }
                                catch { lines = null; }
                            }
                            result.Add(new ReceptionistCallDto
                            {
                                Id = r["CallId"] as string,
                                Name = r["CallerName"] as string ?? "Caller",
                                Phone = r["CallerPhone"] as string,
                                Service = r["ServiceName"] as string ?? "General inquiry",
                                Time = startedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                                DateLabel = r["DateLabel"] as string ?? startedUtc.ToString("dd/MM HH:mm"),
                                Status = r["Status"] as string ?? "answered",
                                Duration = string.Format("{0:00}:{1:00}", durSec / 60, durSec % 60),
                                Summary = r["Summary"] as string,
                                CalendarNote = r["CalendarNote"] as string,
                                RecordingUrl = r["RecordingUrl"] as string,
                                Transcript = lines
                            });
                        }
                    }
                }
            }
            return result;
        }

        public bool HasCallSince(string tenantId, DateTime sinceUtc)
        {
            EnsureSchema();
            if (!_sqlAvailable)
            {
                List<ReceptionistCallDto> list;
                if (_memCalls.TryGetValue(tenantId, out list))
                {
                    lock (list)
                    {
                        return list.Any(c =>
                        {
                            DateTime dt;
                            return DateTime.TryParse(c.Time, out dt) && dt.ToUniversalTime() >= sinceUtc;
                        });
                    }
                }
                return false;
            }

            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.ReceptionistCalls WHERE TenantId = @tid AND StartedAtUtc >= @since", conn))
                {
                    cmd.Parameters.AddWithValue("@tid", tenantId);
                    cmd.Parameters.AddWithValue("@since", sinceUtc);
                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public ReceptionistBookingDto SaveBooking(string tenantId, ReceptionistBookingDto booking)
        {
            EnsureSchema();
            if (string.IsNullOrWhiteSpace(booking.Id)) booking.Id = Guid.NewGuid().ToString("D");
            if (string.IsNullOrWhiteSpace(booking.Mode)) booking.Mode = "ai_phone";
            if (string.IsNullOrWhiteSpace(booking.Status)) booking.Status = "confirmed";

            if (!_sqlAvailable)
            {
                var list = _memBookings.GetOrAdd(tenantId, _ => new List<ReceptionistBookingDto>());
                lock (list) { list.Insert(0, booking); }
                return booking;
            }

            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                var sql = @"
INSERT INTO dbo.ReceptionistBookings (BookingId, TenantId, CallerName, CallerPhone, CallerEmail, StartsAtIso, Mode, Status, Notes)
VALUES (@BookingId, @TenantId, @CallerName, @CallerPhone, @CallerEmail, @StartsAtIso, @Mode, @Status, @Notes);";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@BookingId", booking.Id);
                    cmd.Parameters.AddWithValue("@TenantId", tenantId);
                    cmd.Parameters.AddWithValue("@CallerName", booking.CallerName ?? "Client");
                    cmd.Parameters.AddWithValue("@CallerPhone", booking.CallerPhone ?? "");
                    cmd.Parameters.AddWithValue("@CallerEmail", (object)booking.CallerEmail ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@StartsAtIso", booking.StartsAt ?? DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-ddTHH:mm:ssZ"));
                    cmd.Parameters.AddWithValue("@Mode", booking.Mode);
                    cmd.Parameters.AddWithValue("@Status", booking.Status);
                    cmd.Parameters.AddWithValue("@Notes", (object)booking.Notes ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
            return booking;
        }

        public List<ReceptionistBookingDto> ListBookings(string tenantId, int limit = 50)
        {
            EnsureSchema();
            if (!_sqlAvailable)
            {
                List<ReceptionistBookingDto> list;
                if (_memBookings.TryGetValue(tenantId, out list))
                {
                    lock (list) { return list.Take(limit).ToList(); }
                }
                return new List<ReceptionistBookingDto>();
            }

            var result = new List<ReceptionistBookingDto>();
            using (var conn = new SqlConnection(GetConnectionString()))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT TOP (@lim) * FROM dbo.ReceptionistBookings WHERE TenantId = @tid ORDER BY CreatedAtUtc DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@lim", limit);
                    cmd.Parameters.AddWithValue("@tid", tenantId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            result.Add(new ReceptionistBookingDto
                            {
                                Id = r["BookingId"] as string,
                                CallerName = r["CallerName"] as string ?? "Client",
                                CallerPhone = r["CallerPhone"] as string ?? "",
                                CallerEmail = r["CallerEmail"] as string,
                                StartsAt = r["StartsAtIso"] as string ?? "",
                                Mode = r["Mode"] as string ?? "ai_phone",
                                Status = r["Status"] as string ?? "confirmed",
                                Notes = r["Notes"] as string
                            });
                        }
                    }
                }
            }
            return result;
        }

        private static ReceptionistTenantRecord ReadTenant(IDataRecord r)
        {
            var cfgJson = r["ConfigJson"] as string;
            ReceptionistConfigDto cfg = null;
            if (!string.IsNullOrWhiteSpace(cfgJson))
            {
                try { cfg = JsonConvert.DeserializeObject<ReceptionistConfigDto>(cfgJson); }
                catch { cfg = null; }
            }
            return new ReceptionistTenantRecord
            {
                TenantId = r["TenantId"] as string,
                OwnerUserId = r["OwnerUserId"] as string,
                ApiKey = r["ApiKey"] as string,
                TwilioNumber = r["TwilioNumber"] as string ?? DefaultTwilioNumber(),
                PlanId = r["PlanId"] as string ?? "free",
                MinutesUsed = Convert.ToInt32(r["MinutesUsed"]),
                MinutesLimit = Convert.ToInt32(r["MinutesLimit"]),
                StripeCustomerId = r["StripeCustomerId"] as string,
                StripeSubscriptionId = r["StripeSubscriptionId"] as string,
                PaymentFailed = Convert.ToBoolean(r["PaymentFailed"]),
                ApnsToken = r["ApnsToken"] as string,
                FcmToken = r["FcmToken"] as string,
                CreatedAtUtc = Convert.ToDateTime(r["CreatedAtUtc"]),
                PaidUntilUtc = r["PaidUntilUtc"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["PaidUntilUtc"]),
                Config = cfg ?? ReceptionistConfigDto.CreateDefault()
            };
        }

        public static string NormalizeDigits(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return "";
            return new string(phone.Where(char.IsDigit).ToArray());
        }

        public static string NormalizeBcp47(string lang)
        {
            if (string.IsNullOrWhiteSpace(lang)) return "pt-BR";
            var l = lang.Trim().ToLowerInvariant();
            if (l.StartsWith("pt")) return "pt-BR";
            if (l.StartsWith("es")) return "es-ES";
            if (l.StartsWith("pl")) return "pl-PL";
            if (l.StartsWith("en")) return "en-US";
            return lang.Trim();
        }
    }
}
