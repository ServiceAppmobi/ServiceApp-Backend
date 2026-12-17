using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ServiceApp.MobileApi;

// Stage 5B: Receptionist voices / live-token / voice-preview / calls /
// bookings / Twilio voice webhook, ported from legacy
// ReceptionistController (main) sections 2, 3 (calls/bookings) and 5.
// Same routes, verbs, JSON field names, error bodies, 402 paid gate and
// config key names. The controller is AllowAnonymous in legacy: no global
// Api-Key on these routes; tenant access = per-tenant x-api-key OR Bearer
// matching the tenant owner (BillingService.AuthorizeTenant, stage 4C).
// Store failures return 503 receptionist_unavailable (stage 4C pattern)
// instead of legacy's unhandled 500. Voice-preview keeps legacy's bare
// 401 (no body) on tenant-auth failure.

public record VoicePreviewResult(int Status, byte[]? Wav, object? ErrorBody);
public record TwilioVoiceResult(int Status, string Xml);

public class ReceptionistVoiceService
{
    private readonly ITenantRepository _tenants;
    private readonly IReceptionistActivityRepository _activity;
    private readonly IGeminiLiveClient _gemini;
    private readonly BillingService _billing;
    private readonly LegacyConfig _cfg;

    public ReceptionistVoiceService(ITenantRepository tenants,
        IReceptionistActivityRepository activity, IGeminiLiveClient gemini,
        BillingService billing, LegacyConfig cfg)
    {
        _tenants = tenants; _activity = activity; _gemini = gemini;
        _billing = billing; _cfg = cfg;
    }

    // Legacy ReceptionistStore.CuratedVoices, unchanged.
    public static readonly List<ReceptionistVoiceOptionDto> CuratedVoices = new()
    {
        Voice("Aoede", "Sofia (Aoede) — Warm & Natural", "female", "warm"),
        Voice("Kore", "Clara (Kore) — Clear & Professional", "female", "professional"),
        Voice("Leda", "Elena (Leda) — Friendly & Energetic", "female", "friendly"),
        Voice("Zephyr", "Maya (Zephyr) — Calm & Empathetic", "female", "calm"),
        Voice("Puck", "Lucas (Puck) — Upbeat & Conversational", "male", "friendly"),
        Voice("Charon", "Mateo (Charon) — Deep & Confident", "male", "professional"),
        Voice("Fenrir", "Rafael (Fenrir) — Direct & Steady", "male", "calm")
    };
    private static ReceptionistVoiceOptionDto Voice(string id, string name,
        string gender, string style) => new()
    {
        Id = id, Name = name, Gender = gender, Style = style,
        Languages = new List<string>
            { "pt-BR", "es-ES", "en-US", "fr-FR", "pl-PL", "de-DE", "it-IT", "nl-NL" }
    };

    private static BillingResult TenantUnauthorized() => new(401, new
    {
        error = "tenant_unauthorized",
        message = "Please sign in again to access your Receptionist account.",
        action = "sign_in"
    });
    private static BillingResult Unavailable() => new(503, new
    {
        error = "receptionist_unavailable",
        message = "Receptionist is temporarily unavailable. Please retry.",
        action = "retry"
    });

    public BillingResult ListVoices(string tenantId, TenantAuthContext auth)
    {
        try
        {
            return _billing.AuthorizeTenant(tenantId, auth) == null
                ? TenantUnauthorized()
                : new BillingResult(200, CuratedVoices);
        }
        catch { return Unavailable(); }
    }

    public async Task<BillingResult> CreateLiveTokenAsync(string tenantId,
        TenantAuthContext auth)
    {
        ReceptionistTenant? tenant;
        try { tenant = _billing.AuthorizeTenant(tenantId, auth); }
        catch { return Unavailable(); }
        if (tenant == null) return TenantUnauthorized();
        // Paid gate (legacy): Auto / Auto Calendar needs a paid, unexpired
        // subscription with minutes left; manual-mode testing is not gated.
        if (tenant.Config != null
            && !string.Equals(tenant.Config.Mode, "manual",
                StringComparison.OrdinalIgnoreCase)
            && !_billing.HasPaidSubscription(tenant))
            return BillingService.PaymentRequired(tenant);
        try
        {
            var tokenResp = await _gemini.CreateEphemeralTokenAsync(tenant.Config)
                .ConfigureAwait(false);
            return new BillingResult(200, tokenResp);
        }
        catch (Exception ex)
        {
            return new BillingResult(502, new { error = ex.Message });
        }
    }

    public async Task<VoicePreviewResult> VoicePreviewAsync(string tenantId,
        ReceptionistVoicePreviewRequest? req, TenantAuthContext auth)
    {
        ReceptionistTenant? tenant;
        try { tenant = _billing.AuthorizeTenant(tenantId, auth); }
        catch
        {
            return new VoicePreviewResult(503, null, new
            {
                error = "receptionist_unavailable",
                message = "Receptionist is temporarily unavailable. Please retry.",
                action = "retry"
            });
        }
        // Legacy: bare 401, no JSON body.
        if (tenant == null) return new VoicePreviewResult(401, null, null);
        var voice = req != null && !string.IsNullOrWhiteSpace(req.VoiceName)
            ? req.VoiceName
            : tenant.Config?.VoiceName ?? "Aoede";
        var lang = req != null && !string.IsNullOrWhiteSpace(req.Language)
            ? req.Language
            : tenant.Config?.VoiceLanguage ?? "pt-BR";
        var text = req != null && !string.IsNullOrWhiteSpace(req.Text)
            ? req.Text
            : !string.IsNullOrWhiteSpace(GeminiLive.EffectiveGreeting(tenant.Config))
                ? GeminiLive.EffectiveGreeting(tenant.Config)
                : GeminiLive.StandardGreeting(lang);
        try
        {
            var wav = await _gemini.SynthesizePreviewWavAsync(voice, lang, text)
                .ConfigureAwait(false);
            return new VoicePreviewResult(200, wav, null);
        }
        catch (Exception ex)
        {
            return new VoicePreviewResult(502, null, new { error = ex.Message });
        }
    }

    public BillingResult ListCalls(string tenantId, TenantAuthContext auth)
    {
        try
        {
            var tenant = _billing.AuthorizeTenant(tenantId, auth);
            return tenant == null ? TenantUnauthorized()
                : new BillingResult(200, _activity.ListCalls(tenant.TenantId));
        }
        catch { return Unavailable(); }
    }

    public BillingResult UpdateCallStatus(string tenantId, string callId,
        string? status, TenantAuthContext auth)
    {
        try
        {
            var tenant = _billing.AuthorizeTenant(tenantId, auth);
            if (tenant == null) return TenantUnauthorized();
            // Legacy BadRequest("Status required.") -> 400 {message}.
            if (string.IsNullOrWhiteSpace(status))
                return new BillingResult(400, new { message = "Status required." });
            var updated = _activity.UpdateCallStatus(tenant.TenantId, callId, status);
            return updated
                ? new BillingResult(200, new { updated = true, status })
                : new BillingResult(404, null);
        }
        catch { return Unavailable(); }
    }

    public BillingResult ListBookings(string tenantId, TenantAuthContext auth)
    {
        try
        {
            var tenant = _billing.AuthorizeTenant(tenantId, auth);
            return tenant == null ? TenantUnauthorized()
                : new BillingResult(200, _activity.ListBookings(tenant.TenantId));
        }
        catch { return Unavailable(); }
    }

    // ---- Twilio incoming voice webhook (legacy section 5) ----

    private const string HangupTwiml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Response><Hangup/></Response>";

    // Twilio request signature: HMAC-SHA1 with the account auth token over
    // URL + sorted POST params. Enforced when TwilioAuthToken is
    // configured; skipped only when unconfigured (legacy/dev behaviour —
    // TwilioAuthToken must be set before cutover). Candidate URLs cover
    // TLS termination at the load balancer, exactly as legacy.
    public bool IsTwilioSignatureValid(string? signature,
        IReadOnlyDictionary<string, string> form, IEnumerable<string> candidateUrls)
    {
        var authToken = _cfg.TwilioAuthToken;
        if (string.IsNullOrWhiteSpace(authToken)) return true;
        if (string.IsNullOrWhiteSpace(signature)) return false;
        var paramSuffix = new StringBuilder();
        foreach (var key in form.Keys.OrderBy(k => k, StringComparer.Ordinal))
            paramSuffix.Append(key).Append(form[key] ?? string.Empty);
        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(authToken.Trim()));
        foreach (var candidate in candidateUrls.Distinct())
        {
            var hash = hmac.ComputeHash(
                Encoding.UTF8.GetBytes(candidate + paramSuffix));
            if (TenantFactory.FixedTimeEquals(
                    Convert.ToBase64String(hash), signature.Trim()))
                return true;
        }
        return false;
    }

    internal static string XmlEscape(string? value) => (value ?? "")
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&apos;");

    public TwilioVoiceResult TwilioIncomingVoice(
        IReadOnlyDictionary<string, string> form,
        IReadOnlyDictionary<string, string> query,
        string? signature, IReadOnlyList<string> candidateUrls,
        string host, bool isLoopback)
    {
        if (!IsTwilioSignatureValid(signature, form, candidateUrls))
            return new TwilioVoiceResult(403, HangupTwiml);
        string? Get(string name) =>
            form.TryGetValue(name, out var f) ? f
            : query.TryGetValue(name, out var q) ? q : null;
        var toNumber = Get("To");
        var forwardedFrom = Get("ForwardedFrom");
        var fromNumber = Get("From") ?? "";
        var callSid = Get("CallSid") ?? Guid.NewGuid().ToString("D");
        var explicitTenantId = query.TryGetValue("tenantId", out var t) ? t : null;

        ReceptionistTenant? tenant;
        try
        {
            tenant = !string.IsNullOrWhiteSpace(explicitTenantId)
                ? _tenants.GetTenant(explicitTenantId)
                : _activity.FindTenantByPhoneNumber(forwardedFrom)
                    ?? _activity.FindTenantByPhoneNumber(toNumber);
            // Legacy passed toNumber as the provision phone, which became
            // the default tenant's TransferNumber and made unknown numbers
            // Dial themselves; provision without a transfer number instead.
            tenant ??= _tenants.ProvisionOrGetByOwner(
                "default-twilio", "ServiceApp", "", null, "pt-BR");
        }
        catch
        {
            // Store down: 503 + Hangup so Twilio sees a retryable failure
            // instead of legacy's unhandled 500 HTML.
            return new TwilioVoiceResult(503, HangupTwiml);
        }

        // Paid gate + manual mode: AI answers only in Auto/Auto Calendar
        // with a paid subscription (legacy).
        var aiAllowed = _billing.HasPaidSubscription(tenant)
            && tenant.Config != null
            && !string.Equals(tenant.Config.Mode, "manual",
                StringComparison.OrdinalIgnoreCase);
        if (!aiAllowed)
        {
            if (tenant.Config != null
                && !string.IsNullOrWhiteSpace(tenant.Config.TransferNumber))
            {
                return new TwilioVoiceResult(200,
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Response><Dial>"
                    + XmlEscape(tenant.Config.TransferNumber)
                    + "</Dial></Response>");
            }
            return new TwilioVoiceResult(200, HangupTwiml);
        }

        var wsScheme = isLoopback ? "ws" : "wss";
        // Same stream path as legacy IIS handler: no Twilio config change
        // needed at DNS cutover.
        var streamUrl = wsScheme + "://" + host
            + "/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx";
        var twiml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
            + "<Response><Connect>"
            + "<Stream url=\"" + XmlEscape(streamUrl) + "\">"
            + "<Parameter name=\"tenantId\" value=\"" + XmlEscape(tenant.TenantId) + "\" />"
            + "<Parameter name=\"callerPhone\" value=\"" + XmlEscape(fromNumber) + "\" />"
            + "<Parameter name=\"callSid\" value=\"" + XmlEscape(callSid) + "\" />"
            + "</Stream></Connect></Response>";
        return new TwilioVoiceResult(200, twiml);
    }
}

public static class ReceptionistVoiceEndpoints
{
    // Same TenantAuthContext construction as Program.cs billing routes.
    internal static TenantAuthContext TenantAuth(HttpRequest req, LegacyConfig cfg,
        TokenService tokens)
    {
        var claims = tokens.Validate(Auth.Bearer(req));
        var ids = new List<string>();
        if (claims != null)
        {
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

    private static IResult Json(BillingResult r) =>
        r.Body == null ? Results.StatusCode(r.Status)
            : Results.Json(r.Body, statusCode: r.Status);

    public static void MapReceptionistVoice(this WebApplication app)
    {
        app.UseWebSockets();

        app.MapGet("/api/tenants/{tenantId}/voices",
            (string tenantId, HttpRequest req, LegacyConfig cfg,
                TokenService tokens, ReceptionistVoiceService voice) =>
                Json(voice.ListVoices(tenantId, TenantAuth(req, cfg, tokens))));
        app.MapPost("/api/tenants/{tenantId}/live-token",
            async (string tenantId, HttpRequest req, LegacyConfig cfg,
                TokenService tokens, ReceptionistVoiceService voice) =>
                Json(await voice.CreateLiveTokenAsync(tenantId,
                    TenantAuth(req, cfg, tokens))));
        app.MapPost("/api/tenants/{tenantId}/voice-preview",
            async (string tenantId, HttpRequest req, LegacyConfig cfg,
                TokenService tokens, ReceptionistVoiceService voice) =>
            {
                ReceptionistVoicePreviewRequest? body = null;
                try
                {
                    var raw = await new StreamReader(req.Body).ReadToEndAsync();
                    if (!string.IsNullOrWhiteSpace(raw))
                        body = JsonSerializer.Deserialize<ReceptionistVoicePreviewRequest>(
                            raw, new JsonSerializerOptions
                                { PropertyNameCaseInsensitive = true });
                }
                catch { body = null; }
                var r = await voice.VoicePreviewAsync(tenantId, body,
                    TenantAuth(req, cfg, tokens));
                if (r.Wav != null) return Results.Bytes(r.Wav, "audio/wav");
                return r.ErrorBody == null ? Results.StatusCode(r.Status)
                    : Results.Json(r.ErrorBody, statusCode: r.Status);
            });
        app.MapGet("/api/tenants/{tenantId}/calls",
            (string tenantId, HttpRequest req, LegacyConfig cfg,
                TokenService tokens, ReceptionistVoiceService voice) =>
                Json(voice.ListCalls(tenantId, TenantAuth(req, cfg, tokens))));
        app.MapPatch("/api/tenants/{tenantId}/calls/{callId}",
            async (string tenantId, string callId, HttpRequest req,
                LegacyConfig cfg, TokenService tokens,
                ReceptionistVoiceService voice) =>
            {
                string? status = null;
                try
                {
                    var raw = await new StreamReader(req.Body).ReadToEndAsync();
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        var body = JsonSerializer.Deserialize<ReceptionistUpdateCallStatusRequest>(
                            raw, new JsonSerializerOptions
                                { PropertyNameCaseInsensitive = true });
                        status = body?.Status;
                    }
                }
                catch { status = null; }
                return Json(voice.UpdateCallStatus(tenantId, callId, status,
                    TenantAuth(req, cfg, tokens)));
            });
        app.MapGet("/api/tenants/{tenantId}/bookings",
            (string tenantId, HttpRequest req, LegacyConfig cfg,
                TokenService tokens, ReceptionistVoiceService voice) =>
                Json(voice.ListBookings(tenantId, TenantAuth(req, cfg, tokens))));

        async Task<IResult> TwilioVoice(HttpRequest req, LegacyConfig cfg,
            ReceptionistVoiceService voice)
        {
            var form = new Dictionary<string, string>();
            if (req.HasFormContentType)
            {
                var parsed = await req.ReadFormAsync();
                foreach (var kv in parsed)
                    form[kv.Key] = kv.Value.FirstOrDefault() ?? "";
            }
            var query = new Dictionary<string, string>();
            foreach (var kv in req.Query)
                query[kv.Key] = kv.Value.FirstOrDefault() ?? "";
            var pathAndQuery = req.Path + req.QueryString;
            var candidates = new List<string>
            {
                req.Scheme + "://" + req.Host + pathAndQuery,
                "https://" + req.Host + pathAndQuery,
                "http://" + req.Host + pathAndQuery
            };
            var forwardedHost = req.Headers["X-Forwarded-Host"].FirstOrDefault();
            var forwardedProto = req.Headers["X-Forwarded-Proto"].FirstOrDefault()
                ?? "https";
            if (!string.IsNullOrWhiteSpace(forwardedHost))
                candidates.Add(forwardedProto + "://" + forwardedHost + pathAndQuery);
            if (!string.IsNullOrWhiteSpace(cfg.HostUrl))
                candidates.Add(cfg.HostUrl.TrimEnd('/') + pathAndQuery);
            var isLoopback = req.Host.Host is "localhost" or "127.0.0.1" or "::1";
            var r = voice.TwilioIncomingVoice(form, query,
                req.Headers["X-Twilio-Signature"].FirstOrDefault(),
                candidates, req.Host.ToString(), isLoopback);
            return Results.Text(r.Xml, "application/xml", Encoding.UTF8, r.Status);
        }
        app.MapPost("/api/receptionist/twilio/voice", TwilioVoice);
        app.MapGet("/api/receptionist/twilio/voice", TwilioVoice);

        async Task TwilioStream(HttpContext ctx, ITenantRepository tenants,
            IReceptionistActivityRepository activity, BillingService billing,
            LegacyConfig cfg, IHttpClientFactory httpFactory)
        {
            if (!ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = 400;
                ctx.Response.ContentType = "text/plain";
                await ctx.Response.WriteAsync(
                    "WebSocket connection required for Twilio Media Streams.");
                return;
            }
            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            var bridge = new GeminiTwilioBridge(ws, tenants, activity, billing,
                cfg, httpFactory);
            await bridge.RunAsync();
        }
        // Legacy IIS handler path (TwiML above points here) + clean alias.
        app.Map("/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx", TwilioStream);
        app.Map("/api/receptionist/twilio/stream", TwilioStream);
    }
}
