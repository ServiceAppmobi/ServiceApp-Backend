using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using ServiceApp.MobileApi;
using Xunit;
namespace ServiceApp.MobileApi.Tests;

// Stage 5B: Receptionist voices / live-token / voice-preview / calls /
// bookings / Twilio webhook + media-stream bridge helpers, legacy
// contract (routes' service layer; no live Gemini/Twilio/SQL).
public class FakeGemini : IGeminiLiveClient
{
    public int TokenCalls, PreviewCalls;
    public string? LastVoice, LastLang, LastText;
    public Exception? FailWith;
    public Task<ReceptionistLiveTokenResponse> CreateEphemeralTokenAsync(
        ReceptionistConfig? cfg)
    {
        TokenCalls++;
        if (FailWith != null) throw FailWith;
        return Task.FromResult(new ReceptionistLiveTokenResponse
        {
            Token = "auth_tokens/fake",
            Model = "models/gemini-4-live",
            VoiceName = cfg?.VoiceName ?? "Aoede",
            VoiceLanguage = cfg?.VoiceLanguage ?? "pt-BR",
            WebSocketUrl = "wss://example.test?access_token=auth_tokens%2Ffake",
            SystemInstruction = GeminiLive.BuildSystemInstruction(cfg),
            ExpiresAt = "2026-12-17T12:15:00Z"
        });
    }
    public Task<byte[]> SynthesizePreviewWavAsync(string? voiceName,
        string? languageCode, string? textToSpeak)
    {
        PreviewCalls++; LastVoice = voiceName; LastLang = languageCode;
        LastText = textToSpeak;
        if (FailWith != null) throw FailWith;
        return Task.FromResult(GeminiLive.WrapPcm16AsWav(new byte[480], 24000, 1, 16));
    }
}

public class Stage5BVoiceTests
{
    private static LegacyConfig Cfg(Dictionary<string, string?>? extra = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["Api-Key"] = "app-key"
        };
        if (extra != null) foreach (var kv in extra) values[kv.Key] = kv.Value;
        return new LegacyConfig(new ConfigurationBuilder()
            .AddInMemoryCollection(values).Build());
    }

    private sealed class Setup
    {
        public required InMemoryTenantRepository Tenants;
        public required InMemoryReceptionistActivityRepository Activity;
        public required FakeGemini Gemini;
        public required BillingService Billing;
        public required ReceptionistVoiceService Voice;
        public required LegacyConfig Config;
    }

    private static Setup Make(LegacyConfig? cfg = null)
    {
        cfg ??= Cfg();
        var tenants = new InMemoryTenantRepository();
        var activity = new InMemoryReceptionistActivityRepository(tenants,
            tenants.AllTenants);
        var gemini = new FakeGemini();
        var billing = new BillingService(new PlanCatalog(), tenants,
            new FakeStripe(), cfg);
        return new Setup
        {
            Tenants = tenants, Activity = activity, Gemini = gemini,
            Billing = billing, Config = cfg,
            Voice = new ReceptionistVoiceService(tenants, activity, gemini,
                billing, cfg)
        };
    }

    private static ReceptionistTenant AddTenant(Setup s, string owner = "pawel",
        string mode = "manual", bool paid = false, string? transfer = null,
        string? twilioNumber = null)
    {
        var t = s.Tenants.ProvisionOrGetByOwner(owner, "Biz", "Owner",
            transfer, "pt");
        t.Config.Mode = mode;
        if (transfer != null) t.Config.TransferNumber = transfer;
        if (twilioNumber != null) t.TwilioNumber = twilioNumber;
        if (paid)
        {
            t.PlanId = "pro"; t.MinutesLimit = 300; t.MinutesUsed = 0;
            t.SubscriptionStatus = "active";
            t.PaidUntilUtc = DateTime.UtcNow.AddMonths(1);
        }
        s.Tenants.SaveTenant(t);
        return t;
    }
    private static TenantAuthContext Key(ReceptionistTenant t) =>
        new(Array.Empty<string>(), t.ApiKey, false, false);
    private static TenantAuthContext Bearer(string user) =>
        new(new[] { user }, null, true, false);
    private static readonly TenantAuthContext Anon = TenantAuthContext.Anonymous;
    private static JsonElement Json(object? body) =>
        JsonSerializer.SerializeToElement(body);

    [Fact] public void CuratedVoicesMatchLegacy()
    {
        var s = Make(); var t = AddTenant(s);
        var r = s.Voice.ListVoices(t.TenantId, Key(t));
        Assert.Equal(200, r.Status);
        var voices = (List<ReceptionistVoiceOptionDto>)r.Body!;
        Assert.Equal(new[] { "Aoede", "Kore", "Leda", "Zephyr", "Puck", "Charon", "Fenrir" },
            voices.Select(v => v.Id).ToArray());
        Assert.Equal("Sofia (Aoede) — Warm & Natural", voices[0].Name);
        Assert.Equal("female", voices[0].Gender);
        Assert.Equal("male", voices[6].Gender);
        Assert.All(voices, v => Assert.Equal(
            new[] { "pt-BR", "es-ES", "en-US", "fr-FR", "pl-PL", "de-DE", "it-IT", "nl-NL" },
            v.Languages!.ToArray()));
        var json = Json(voices[0]);
        Assert.Equal(new[] { "id", "name", "gender", "style", "languages" },
            json.EnumerateObject().Select(p => p.Name).ToArray());
    }

    [Fact] public void TenantAuthRequiredForVoicesCallsBookings()
    {
        var s = Make(); var t = AddTenant(s);
        foreach (var r in new[]
        {
            s.Voice.ListVoices(t.TenantId, Anon),
            s.Voice.ListCalls(t.TenantId, Anon),
            s.Voice.ListBookings(t.TenantId, Anon),
            // Shared app Api-Key alone never grants tenant access.
            s.Voice.ListCalls(t.TenantId,
                new TenantAuthContext(Array.Empty<string>(), null, false, true)),
            s.Voice.ListCalls("no-such-tenant", Key(t)),
            s.Voice.ListCalls(t.TenantId, Bearer("someone-else"))
        })
        {
            Assert.Equal(401, r.Status);
            Assert.Equal("tenant_unauthorized", Json(r.Body).GetProperty("error").GetString());
            Assert.Equal("sign_in", Json(r.Body).GetProperty("action").GetString());
        }
        Assert.Equal(200, s.Voice.ListCalls(t.TenantId, Bearer("pawel")).Status);
        Assert.Equal(200, s.Voice.ListBookings(t.TenantId, Key(t)).Status);
    }

    [Fact] public async Task LiveTokenGateManualFreeAutoPaid()
    {
        var s = Make();
        var manual = AddTenant(s, "manual-owner", mode: "manual");
        var r = await s.Voice.CreateLiveTokenAsync(manual.TenantId, Key(manual));
        Assert.Equal(200, r.Status);
        var dto = (ReceptionistLiveTokenResponse)r.Body!;
        Assert.Equal("models/gemini-4-live", dto.Model);
        Assert.Equal(new[] { "token", "model", "voice_name", "voice_language",
                "websocket_url", "system_instruction", "expires_at" },
            Json(dto).EnumerateObject().Select(p => p.Name).ToArray());

        var autoFree = AddTenant(s, "auto-owner", mode: "auto");
        r = await s.Voice.CreateLiveTokenAsync(autoFree.TenantId, Key(autoFree));
        Assert.Equal(402, r.Status);
        Assert.Equal("payment_required", Json(r.Body).GetProperty("error").GetString());
        Assert.Equal("free", Json(r.Body).GetProperty("plan").GetString());

        var autoPaid = AddTenant(s, "paid-owner", mode: "calendar", paid: true);
        Assert.Equal(200,
            (await s.Voice.CreateLiveTokenAsync(autoPaid.TenantId, Key(autoPaid))).Status);

        // Minutes exhausted / expired paid subscription re-gates.
        autoPaid.MinutesUsed = autoPaid.MinutesLimit; s.Tenants.SaveTenant(autoPaid);
        Assert.Equal(402,
            (await s.Voice.CreateLiveTokenAsync(autoPaid.TenantId, Key(autoPaid))).Status);
        autoPaid.MinutesUsed = 0;
        autoPaid.PaidUntilUtc = DateTime.UtcNow.AddDays(-1);
        s.Tenants.SaveTenant(autoPaid);
        Assert.Equal(402,
            (await s.Voice.CreateLiveTokenAsync(autoPaid.TenantId, Key(autoPaid))).Status);

        Assert.Equal(401,
            (await s.Voice.CreateLiveTokenAsync(manual.TenantId, Anon)).Status);
    }

    [Fact] public async Task LiveTokenGeminiFailureIs502()
    {
        var s = Make(); var t = AddTenant(s);
        s.Gemini.FailWith = new InvalidOperationException(
            "GeminiApiKey is not configured on the backend.");
        var r = await s.Voice.CreateLiveTokenAsync(t.TenantId, Key(t));
        Assert.Equal(502, r.Status);
        Assert.Equal("GeminiApiKey is not configured on the backend.",
            Json(r.Body).GetProperty("error").GetString());
    }

    [Fact] public async Task VoicePreviewDefaultsAndGreetingRules()
    {
        var s = Make(); var t = AddTenant(s);
        t.Config.VoiceName = "Kore"; t.Config.VoiceLanguage = "pl-PL";
        t.Config.GreetingText = ""; s.Tenants.SaveTenant(t);
        var r = await s.Voice.VoicePreviewAsync(t.TenantId, null, Key(t));
        Assert.Equal(200, r.Status);
        Assert.NotNull(r.Wav);
        Assert.Equal("Kore", s.Gemini.LastVoice);
        Assert.Equal("pl-PL", s.Gemini.LastLang);
        // Empty greeting -> standard, naming no company/service.
        Assert.Equal("Dzień dobry, dziękuję za telefon. W czym mogę pomóc?",
            s.Gemini.LastText);
        Assert.DoesNotContain("ServiceApp", s.Gemini.LastText);

        // Owner greeting used exactly.
        t.Config.GreetingText = "Cześć, tu warsztat Pawła!"; s.Tenants.SaveTenant(t);
        await s.Voice.VoicePreviewAsync(t.TenantId,
            new ReceptionistVoicePreviewRequest { VoiceName = "Puck" }, Key(t));
        Assert.Equal("Puck", s.Gemini.LastVoice);
        Assert.Equal("Cześć, tu warsztat Pawła!", s.Gemini.LastText);

        // Explicit text/language win.
        await s.Voice.VoicePreviewAsync(t.TenantId,
            new ReceptionistVoicePreviewRequest
                { Language = "es-ES", Text = "Hola" }, Key(t));
        Assert.Equal("es-ES", s.Gemini.LastLang);
        Assert.Equal("Hola", s.Gemini.LastText);

        // Legacy bare 401.
        r = await s.Voice.VoicePreviewAsync(t.TenantId, null, Anon);
        Assert.Equal(401, r.Status); Assert.Null(r.Wav); Assert.Null(r.ErrorBody);

        s.Gemini.FailWith = new InvalidOperationException("boom");
        r = await s.Voice.VoicePreviewAsync(t.TenantId, null, Key(t));
        Assert.Equal(502, r.Status);
        Assert.Equal("boom", Json(r.ErrorBody).GetProperty("error").GetString());
    }

    [Fact] public void CallsBookingsListUpdateAndIsolation()
    {
        var s = Make(); var t = AddTenant(s); var other = AddTenant(s, "other");
        s.Activity.SaveCall(t.TenantId, new ReceptionistCallDto
        {
            Id = "call-1", Name = "Ana", Service = "Plumbing",
            Time = "2026-12-17T10:00:00Z", DateLabel = "17/12 10:00",
            Status = "answered", Phone = "+5511999", Duration = "02:00",
            Summary = "Ana — Plumbing",
            Transcript = new List<ReceptionistTranscriptLineDto>
            {
                new() { Speaker = "ai", Role = "assistant", Text = "Olá" },
                new() { Speaker = "client", Role = "user", Text = "Oi" }
            }
        }, durationSeconds: 61);
        s.Activity.SaveCall(other.TenantId, new ReceptionistCallDto
            { Id = "call-2", Name = "Bob", Status = "missed" }, 30);

        var calls = (List<ReceptionistCallDto>)s.Voice.ListCalls(t.TenantId, Key(t)).Body!;
        Assert.Single(calls);
        Assert.Equal("call-1", calls[0].Id);
        Assert.Equal(new[] { "id", "name", "service", "time", "dateLabel", "status",
                "phone", "duration", "summary", "calendar_note", "recording_url",
                "transcript" },
            Json(calls[0]).EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("speaker",
            Json(calls[0].Transcript![0]).EnumerateObject().First().Name);

        // Minute billing: ceil(61/60)=2, replay does not bill again.
        Assert.Equal(2, s.Tenants.GetTenant(t.TenantId)!.MinutesUsed);
        s.Activity.SaveCall(t.TenantId, calls[0], 61);
        Assert.Equal(2, s.Tenants.GetTenant(t.TenantId)!.MinutesUsed);
        Assert.Single((List<ReceptionistCallDto>)
            s.Voice.ListCalls(t.TenantId, Key(t)).Body!);

        // Update status: legacy normalisation + echo of sent value.
        var r = s.Voice.UpdateCallStatus(t.TenantId, "call-1", "CALLBACK", Key(t));
        Assert.Equal(200, r.Status);
        Assert.Equal("CALLBACK", Json(r.Body).GetProperty("status").GetString());
        Assert.Equal("callback",
            ((List<ReceptionistCallDto>)s.Voice.ListCalls(t.TenantId, Key(t)).Body!)[0].Status);
        s.Voice.UpdateCallStatus(t.TenantId, "call-1", "bogus", Key(t));
        Assert.Equal("answered",
            ((List<ReceptionistCallDto>)s.Voice.ListCalls(t.TenantId, Key(t)).Body!)[0].Status);
        Assert.Equal(400, s.Voice.UpdateCallStatus(t.TenantId, "call-1", " ", Key(t)).Status);
        Assert.Equal("Status required.", Json(s.Voice
            .UpdateCallStatus(t.TenantId, "call-1", null, Key(t)).Body)
            .GetProperty("message").GetString());
        Assert.Equal(404, s.Voice.UpdateCallStatus(t.TenantId, "call-2", "missed", Key(t)).Status);
        Assert.Equal(401, s.Voice.UpdateCallStatus(t.TenantId, "call-1", "missed", Anon).Status);

        s.Activity.SaveBooking(t.TenantId, new ReceptionistBookingDto
        {
            Id = "bk-1", CallerName = "Ana", CallerPhone = "+5511999",
            StartsAt = "2026-12-18T14:00:00Z", Notes = "Plumbing"
        });
        // Replay same id: upsert, defaults applied.
        s.Activity.SaveBooking(t.TenantId, new ReceptionistBookingDto
        {
            Id = "bk-1", CallerName = "Ana", CallerPhone = "+5511999",
            StartsAt = "2026-12-18T15:00:00Z", Notes = "Plumbing"
        });
        var bookings = (List<ReceptionistBookingDto>)
            s.Voice.ListBookings(t.TenantId, Key(t)).Body!;
        Assert.Single(bookings);
        Assert.Equal("2026-12-18T15:00:00Z", bookings[0].StartsAt);
        Assert.Equal("ai_phone", bookings[0].Mode);
        Assert.Equal("confirmed", bookings[0].Status);
        Assert.Equal(new[] { "id", "caller_name", "caller_phone", "caller_email",
                "starts_at", "mode", "status", "notes" },
            Json(bookings[0]).EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Empty((List<ReceptionistBookingDto>)
            s.Voice.ListBookings(other.TenantId, Key(other)).Body!);
        Assert.True(s.Activity.HasCallSince(t.TenantId,
            DateTime.Parse("2026-12-17T09:00:00Z").ToUniversalTime()));
        Assert.False(s.Activity.HasCallSince(t.TenantId,
            DateTime.Parse("2026-12-17T11:00:00Z").ToUniversalTime()));
    }

    [Fact] public void PhoneLookupTransferUniqueSharedAmbiguous()
    {
        var s = Make();
        var a = AddTenant(s, "a", transfer: "+55 11 98888-0001");
        var b = AddTenant(s, "b", transfer: "+5511988880002");
        // Both share the default Twilio number.
        Assert.Equal(a.TenantId,
            s.Activity.FindTenantByPhoneNumber("+5511988880001")!.TenantId);
        Assert.Equal(b.TenantId,
            s.Activity.FindTenantByPhoneNumber("5511988880002")!.TenantId);
        // Shared default number is ambiguous: nobody (not most-recent).
        Assert.Null(s.Activity.FindTenantByPhoneNumber(a.TwilioNumber));
        Assert.Null(s.Activity.FindTenantByPhoneNumber("+19999999999"));
        Assert.Null(s.Activity.FindTenantByPhoneNumber(""));
        Assert.Null(s.Activity.FindTenantByPhoneNumber(null));
        // Unique Twilio number matches.
        var c = AddTenant(s, "c", twilioNumber: "+551140000000");
        Assert.Equal(c.TenantId,
            s.Activity.FindTenantByPhoneNumber("+551140000000")!.TenantId);
    }

    private static Dictionary<string, string> Form(params (string, string)[] kv) =>
        kv.ToDictionary(x => x.Item1, x => x.Item2);
    private static readonly Dictionary<string, string> NoQuery = new();
    private static readonly List<string> Urls =
        new() { "https://api-mobile-eu.propertiesplatform.com/api/receptionist/twilio/voice" };

    [Fact] public void TwilioVoicePaidAutoStreamsManualDialsOrHangsUp()
    {
        var s = Make();
        var paid = AddTenant(s, "paid", mode: "auto", paid: true,
            transfer: "+5511988880001");
        var r = s.Voice.TwilioIncomingVoice(
            Form(("To", "+19546338254"), ("ForwardedFrom", "+5511988880001"),
                ("From", "+5511977770000"), ("CallSid", "CA123")),
            NoQuery, null, Urls, "api-mobile-eu.propertiesplatform.com", false);
        Assert.Equal(200, r.Status);
        Assert.Contains("<Connect><Stream url=\"wss://api-mobile-eu.propertiesplatform.com/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx\">", r.Xml);
        Assert.Contains("<Parameter name=\"tenantId\" value=\"" + paid.TenantId + "\" />", r.Xml);
        Assert.Contains("<Parameter name=\"callerPhone\" value=\"+5511977770000\" />", r.Xml);
        Assert.Contains("<Parameter name=\"callSid\" value=\"CA123\" />", r.Xml);

        // Manual + transfer number -> Dial; manual without -> Hangup.
        var manual = AddTenant(s, "manual", mode: "manual",
            transfer: "+5511988880002");
        r = s.Voice.TwilioIncomingVoice(
            Form(("ForwardedFrom", "+5511988880002"), ("From", "+5511")),
            NoQuery, null, Urls, "host", false);
        Assert.Contains("<Dial>+5511988880002</Dial>", r.Xml);
        manual.Config.TransferNumber = ""; s.Tenants.SaveTenant(manual);
        r = s.Voice.TwilioIncomingVoice(
            Form(("tenantId", manual.TenantId)), // form tenantId is not honoured
            Form(("tenantId", manual.TenantId)), null, Urls, "host", false);
        Assert.True(r.Xml.Contains("<Hangup/>"), r.Xml);

        // Unknown number: default-twilio tenant, manual -> Hangup, and the
        // paid tenant above is never used as a fallback.
        r = s.Voice.TwilioIncomingVoice(
            Form(("To", "+19999999999"), ("From", "+5511")),
            NoQuery, null, Urls, "host", false);
        Assert.Equal(200, r.Status);
        Assert.Contains("<Hangup/>", r.Xml);
        Assert.DoesNotContain(paid.TenantId, r.Xml);
        Assert.NotNull(s.Tenants.GetTenantByOwner("default-twilio"));

        // XML escaping of caller-controlled values.
        var paid2 = AddTenant(s, "paid2", mode: "auto", paid: true,
            transfer: "+5511988880003");
        r = s.Voice.TwilioIncomingVoice(
            Form(("ForwardedFrom", "+5511988880003"),
                ("From", "\"><script>"), ("CallSid", "CA&1")),
            NoQuery, null, Urls, "host", true);
        Assert.Contains("ws://host/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx", r.Xml);
        Assert.DoesNotContain("<script>", r.Xml);
        Assert.Contains("CA&amp;1", r.Xml);
    }

    [Fact] public void TwilioSignatureEnforcedWhenTokenConfigured()
    {
        var s = Make(Cfg(new() { ["TwilioAuthToken"] = "test-auth-token" }));
        AddTenant(s, "paid", mode: "auto", paid: true, transfer: "+5511988880001");
        var form = Form(("CallSid", "CA1"), ("From", "+5511"),
            ("ForwardedFrom", "+5511988880001"), ("To", "+19546338254"));
        // Twilio algorithm: HMAC-SHA1(url + sorted key+value), base64.
        var suffix = string.Concat(form.Keys.OrderBy(k => k, StringComparer.Ordinal)
            .Select(k => k + form[k]));
        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes("test-auth-token"));
        var signature = Convert.ToBase64String(
            hmac.ComputeHash(Encoding.UTF8.GetBytes(Urls[0] + suffix)));
        var ok = s.Voice.TwilioIncomingVoice(form, NoQuery, signature, Urls,
            "api-mobile-eu.propertiesplatform.com", false);
        Assert.Equal(200, ok.Status);
        Assert.Contains("<Stream", ok.Xml);
        foreach (var bad in new string?[] { null, "", "invalid-signature" })
        {
            var r = s.Voice.TwilioIncomingVoice(form, NoQuery, bad, Urls,
                "api-mobile-eu.propertiesplatform.com", false);
            Assert.Equal(403, r.Status);
            Assert.Contains("<Hangup/>", r.Xml);
        }
        // Unconfigured token: legacy dev behaviour (skipped).
        var dev = Make();
        Assert.True(dev.Voice.IsTwilioSignatureValid(null, form, Urls));
    }

    [Fact] public void GreetingAndSystemInstructionRules()
    {
        Assert.Equal("Hello, thank you for calling. How can I help you?",
            GeminiLive.StandardGreeting("en-US"));
        Assert.Equal("Olá, obrigado por ligar. Como posso ajudar?",
            GeminiLive.StandardGreeting("pt-BR"));
        var cfg = ReceptionistConfig.CreateDefault();
        cfg.GreetingText = "Hello, thank you for calling ServiceApp. How can I help you today?";
        Assert.Equal("", GeminiLive.EffectiveGreeting(cfg)); // old default = unset
        var instruction = GeminiLive.BuildSystemInstruction(cfg);
        Assert.Contains("Do NOT name or invent any company", instruction);
        cfg.GreetingText = "Bom dia, aqui é a Oficina Silva!";
        instruction = GeminiLive.BuildSystemInstruction(cfg);
        Assert.Contains("exactly this owner-provided greeting, word for word: "
            + "\"Bom dia, aqui é a Oficina Silva!\"", instruction);
        cfg.BookingEnabled = true;
        Assert.Contains("create_booking tool", GeminiLive.BuildSystemInstruction(cfg));
        cfg.BookingEnabled = false;
        Assert.Contains("request_callback tool", GeminiLive.BuildSystemInstruction(cfg));
    }

    [Fact] public void LiveSetupPayloadShapeAndTools()
    {
        var cfg = ReceptionistConfig.CreateDefault();
        cfg.VoiceName = "Kore"; cfg.VoiceLanguage = "es-ES";
        var payload = GeminiLive.BuildLiveSetupPayload(cfg, includeTools: true);
        var setup = payload["setup"]!.AsObject();
        Assert.Equal("models/gemini-4-live", setup["model"]!.GetValue<string>());
        var speech = setup["generationConfig"]!["speechConfig"]!.AsObject();
        Assert.Equal("Kore",
            speech["voiceConfig"]!["prebuiltVoiceConfig"]!["voiceName"]!.GetValue<string>());
        Assert.Equal("es-ES", speech["languageCode"]!.GetValue<string>());
        var tools = setup["tools"]![0]!["functionDeclarations"]!.AsArray();
        Assert.Equal(new[] { "create_booking", "request_callback", "transfer_to_owner" },
            tools.Select(t => t!["name"]!.GetValue<string>()).ToArray());
        Assert.Equal(new[] { "caller_name", "service", "starts_at" },
            tools[0]!["parameters"]!["required"]!.AsArray()
                .Select(x => x!.GetValue<string>()).ToArray());
        var noTools = GeminiLive.BuildLiveSetupPayload(cfg, includeTools: false);
        Assert.Null(noTools["setup"]!["tools"]);
        // Default voice config fallback.
        cfg.VoiceName = "";
        var fallback = GeminiLive.BuildLiveSetupPayload(cfg, false, "Leda");
        Assert.Equal("Leda", fallback["setup"]!["generationConfig"]!["speechConfig"]!
            ["voiceConfig"]!["prebuiltVoiceConfig"]!["voiceName"]!.GetValue<string>());
    }

    private sealed class StubFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;
        public StubFactory(HttpMessageHandler handler) => _handler = handler;
        public HttpClient CreateClient(string name) => new(_handler);
    }
    private sealed class StubHandler : HttpMessageHandler
    {
        public string? LastUrl; public string? LastBody;
        public HttpStatusCode Status = HttpStatusCode.OK;
        public string ResponseBody = "{\"name\":\"auth_tokens/abc\"}";
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUrl = request.RequestUri!.ToString();
            LastBody = request.Content == null ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(Status)
                { Content = new StringContent(ResponseBody) };
        }
    }

    [Fact] public async Task EphemeralTokenRequestMatchesLegacy()
    {
        var handler = new StubHandler();
        var cfg = Cfg(new() { ["GeminiApiKey"] = "fake-key" });
        var client = new GeminiLiveClient(new StubFactory(handler), cfg,
            () => new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc));
        var config = ReceptionistConfig.CreateDefault();
        config.VoiceName = "Zephyr"; config.VoiceLanguage = "fr-FR";
        var r = await client.CreateEphemeralTokenAsync(config);
        Assert.StartsWith(
            "https://generativelanguage.googleapis.com/v1beta/auth_tokens?key=fake-key",
            handler.LastUrl);
        var sent = JsonDocument.Parse(handler.LastBody!).RootElement;
        Assert.Equal(1, sent.GetProperty("uses").GetInt32());
        Assert.Equal("2026-12-17T12:15:00Z", sent.GetProperty("expireTime").GetString());
        Assert.Equal("2026-12-17T12:02:00Z",
            sent.GetProperty("newSessionExpireTime").GetString());
        Assert.Equal("auth_tokens/abc", r.Token);
        Assert.Equal("Zephyr", r.VoiceName);
        Assert.Equal("fr-FR", r.VoiceLanguage);
        Assert.Contains("BidiGenerateContentConstrained?access_token=auth_tokens%2Fabc",
            r.WebSocketUrl);
        Assert.Equal("2026-12-17T12:15:00Z", r.ExpiresAt);

        handler.Status = HttpStatusCode.BadRequest;
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.CreateEphemeralTokenAsync(config));
        Assert.Equal("Gemini ephemeral token request failed: 400", ex.Message);

        var noKey = new GeminiLiveClient(new StubFactory(handler), Cfg());
        ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => noKey.CreateEphemeralTokenAsync(config));
        Assert.Equal("GeminiApiKey is not configured on the backend.", ex.Message);
        // GEMINI_API_KEY alias also accepted (legacy).
        var alias = new GeminiLiveClient(new StubFactory(handler),
            Cfg(new() { ["GEMINI_API_KEY"] = "fake-key-2" }));
        handler.Status = HttpStatusCode.OK;
        Assert.Equal("auth_tokens/abc",
            (await alias.CreateEphemeralTokenAsync(config)).Token);
    }

    [Fact] public void WavAndMuLawTranscoding()
    {
        var wav = GeminiLive.WrapPcm16AsWav(new byte[480], 24000, 1, 16);
        Assert.Equal(44 + 480, wav.Length);
        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal(24000, BitConverter.ToInt32(wav, 24));
        Assert.Equal(480, BitConverter.ToInt32(wav, 40));

        // Silence and round-trip stability.
        Assert.Equal(0, GeminiTwilioBridge.MuLawDecodeSample(
            GeminiTwilioBridge.MuLawEncodeSample(0)));
        foreach (var sample in new short[] { -20000, -1000, 1000, 20000 })
        {
            var roundTrip = GeminiTwilioBridge.MuLawDecodeSample(
                GeminiTwilioBridge.MuLawEncodeSample(sample));
            Assert.True(Math.Abs(roundTrip - sample) < Math.Abs(sample) * 0.1 + 100,
                $"{sample} -> {roundTrip}");
        }
        Assert.Equal(160, GeminiTwilioBridge.MuLawToPcm16(new byte[80]).Length);
        // 24 kHz PCM16 (480 samples) -> 8 kHz mu-law (160 samples).
        Assert.Equal(160, GeminiTwilioBridge.Pcm24kToMuLaw8k(new byte[960]).Length);
        Assert.Equal(
            GeminiTwilioBridge.DeterministicBookingId("CA1", "Ana", "2026-12-18", "Plumbing"),
            GeminiTwilioBridge.DeterministicBookingId("CA1", "Ana", "2026-12-18", "Plumbing"));
        Assert.NotEqual(
            GeminiTwilioBridge.DeterministicBookingId("CA1", "Ana", "2026-12-18", "Plumbing"),
            GeminiTwilioBridge.DeterministicBookingId("CA2", "Ana", "2026-12-18", "Plumbing"));
    }
}
