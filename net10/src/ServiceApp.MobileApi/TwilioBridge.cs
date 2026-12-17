using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
namespace ServiceApp.MobileApi;

// Stage 5B: Twilio Media Streams <-> Gemini Live bridge, ported from
// legacy GeminiTwilioBridge + TwilioMediaStreamHandler.ashx (main):
// G.711 mu-law 8 kHz <-> PCM16 (8 kHz in, 24 kHz out downsampled),
// greeting trigger, barge-in clear, transcripts, create_booking /
// request_callback / transfer_to_owner tools, SMS confirmation via the
// Twilio REST API (same TwilioAccountSid/TwilioAuthToken config names,
// no SDK dependency), call persistence + minute billing, 14-minute cap.
// Safety divergences (wire contract unchanged): the stream's tenantId is
// validated (tenant exists, paid subscription, Auto/Auto Calendar mode)
// before Gemini is connected — legacy answered any direct WebSocket
// connection with a guessed tenantId, bypassing the TwiML paid gate;
// booking ids are deterministic per call so a repeated tool call does
// not duplicate the booking; the transfer tool result no longer echoes
// the owner's number back to the model.

public sealed class GeminiTwilioBridge
{
    private readonly WebSocket _twilioWs;
    private readonly ITenantRepository _tenants;
    private readonly IReceptionistActivityRepository _activity;
    private readonly BillingService _billing;
    private readonly LegacyConfig _cfg;
    private readonly IHttpClientFactory _httpFactory;
    private readonly List<ReceptionistTranscriptLineDto> _transcript = new();
    private readonly object _transcriptLock = new();

    private string? _streamSid;
    private string? _callSid;
    private string? _tenantId;
    private string? _callerPhone;
    private string? _callerName;
    private string? _serviceName;
    private string? _calendarNote;
    private string _callStatus = "answered";
    private DateTime _startedUtc = DateTime.UtcNow;
    private bool _validated;

    public GeminiTwilioBridge(WebSocket twilioWs, ITenantRepository tenants,
        IReceptionistActivityRepository activity, BillingService billing,
        LegacyConfig cfg, IHttpClientFactory httpFactory)
    {
        _twilioWs = twilioWs; _tenants = tenants; _activity = activity;
        _billing = billing; _cfg = cfg; _httpFactory = httpFactory;
    }

    public async Task RunAsync()
    {
        var apiKey = _cfg.GeminiApiKey;
        if (string.IsNullOrEmpty(apiKey)) return; // legacy: log + return

        // Read Twilio events until "start" so the tenant can be validated
        // before any Gemini session (and its cost) is opened.
        ReceptionistTenant? tenant = null;
        var buffer = new byte[32768];
        using var startCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (_twilioWs.State == WebSocketState.Open)
        {
            string? raw;
            try
            {
                raw = await GeminiLive.ReceiveTextMessageAsync(_twilioWs, buffer,
                    startCts.Token).ConfigureAwait(false);
            }
            catch { return; }
            if (raw == null) return;
            var msg = Parse(raw);
            if (msg == null) continue;
            var ev = Str(msg, "event");
            if (ev == "stop") return;
            if (ev != "start") continue; // "connected" etc.
            var start = msg["start"] as JsonObject;
            _streamSid = start != null ? Str(start, "streamSid") : null;
            _callSid = start != null ? Str(start, "callSid") : null;
            var custom = start?["customParameters"] as JsonObject;
            if (custom != null)
            {
                _tenantId = Str(custom, "tenantId");
                _callerPhone = Str(custom, "callerPhone");
                _callSid ??= Str(custom, "callSid");
            }
            tenant = string.IsNullOrWhiteSpace(_tenantId)
                ? null : _tenants.GetTenant(_tenantId);
            break;
        }
        if (tenant == null) { await CloseTwilioAsync().ConfigureAwait(false); return; }
        var mode = tenant.Config?.Mode;
        var aiAllowed = _billing.HasPaidSubscription(tenant)
            && !string.Equals(mode, "manual", StringComparison.OrdinalIgnoreCase);
        if (!aiAllowed) { await CloseTwilioAsync().ConfigureAwait(false); return; }
        _validated = true;
        _startedUtc = DateTime.UtcNow;

        try
        {
            using var geminiWs = new ClientWebSocket();
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(14));
            var geminiUri = new Uri(GeminiLive.LiveWebSocketBaseUrl
                + "?key=" + Uri.EscapeDataString(apiKey));
            await geminiWs.ConnectAsync(geminiUri, cts.Token).ConfigureAwait(false);
            var setup = GeminiLive.BuildLiveSetupPayload(tenant.Config, true,
                _cfg.ReceptionistDefaultVoice);
            await GeminiLive.SendJsonAsync(geminiWs, setup, cts.Token)
                .ConfigureAwait(false);

            var twilioLoop = Task.Run(() => PumpTwilioToGeminiAsync(geminiWs, cts));
            var geminiLoop = Task.Run(() => PumpGeminiToTwilioAsync(geminiWs, cts));
            await Task.WhenAny(twilioLoop, geminiLoop).ConfigureAwait(false);
            cts.Cancel();
            try { await Task.WhenAll(twilioLoop, geminiLoop).ConfigureAwait(false); }
            catch { }
            try
            {
                if (geminiWs.State == WebSocketState.Open)
                    await geminiWs.CloseAsync(WebSocketCloseStatus.NormalClosure,
                        "call ended", CancellationToken.None).ConfigureAwait(false);
            }
            catch { }
        }
        catch { /* Gemini connect/stream failure: call still persisted below */ }
        finally
        {
            PersistCompletedCall();
        }
    }

    private async Task CloseTwilioAsync()
    {
        try
        {
            if (_twilioWs.State == WebSocketState.Open)
                await _twilioWs.CloseAsync(WebSocketCloseStatus.NormalClosure,
                    "call ended", CancellationToken.None).ConfigureAwait(false);
        }
        catch { }
    }

    private static JsonObject? Parse(string raw)
    {
        try { return JsonNode.Parse(raw) as JsonObject; }
        catch { return null; }
    }
    private static string? Str(JsonObject obj, string name) =>
        obj[name] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private async Task PumpTwilioToGeminiAsync(ClientWebSocket geminiWs,
        CancellationTokenSource cts)
    {
        var buffer = new byte[32768];
        while (_twilioWs.State == WebSocketState.Open && !cts.IsCancellationRequested)
        {
            string? raw;
            try
            {
                raw = await GeminiLive.ReceiveTextMessageAsync(_twilioWs, buffer,
                    cts.Token).ConfigureAwait(false);
            }
            catch { break; }
            if (raw == null) break;
            var msg = Parse(raw);
            if (msg == null) continue;
            var ev = Str(msg, "event");
            if (ev == "media" && geminiWs.State == WebSocketState.Open)
            {
                var payloadB64 = (msg["media"] as JsonObject) is JsonObject media
                    ? Str(media, "payload") : null;
                if (string.IsNullOrEmpty(payloadB64)) continue;
                byte[] mulawBytes;
                try { mulawBytes = Convert.FromBase64String(payloadB64); }
                catch { continue; }
                var pcm8k = MuLawToPcm16(mulawBytes);
                await GeminiLive.SendJsonAsync(geminiWs, new JsonObject
                {
                    ["realtimeInput"] = new JsonObject
                    {
                        ["audio"] = new JsonObject
                        {
                            ["data"] = Convert.ToBase64String(pcm8k),
                            ["mimeType"] = "audio/pcm;rate=8000"
                        }
                    }
                }, cts.Token).ConfigureAwait(false);
            }
            else if (ev == "stop")
            {
                break;
            }
        }
    }

    private async Task PumpGeminiToTwilioAsync(ClientWebSocket geminiWs,
        CancellationTokenSource cts)
    {
        var buffer = new byte[65536];
        var greetingTriggered = false;
        while (geminiWs.State == WebSocketState.Open
            && _twilioWs.State == WebSocketState.Open
            && !cts.IsCancellationRequested)
        {
            string? raw;
            try
            {
                raw = await GeminiLive.ReceiveTextMessageAsync(geminiWs, buffer,
                    cts.Token).ConfigureAwait(false);
            }
            catch { break; }
            if (raw == null) break;
            var msg = Parse(raw);
            if (msg == null) continue;

            if (!greetingTriggered && msg["setupComplete"] != null)
            {
                greetingTriggered = true;
                await GeminiLive.SendJsonAsync(geminiWs, new JsonObject
                {
                    ["realtimeInput"] = new JsonObject
                    {
                        ["text"] = "The phone just connected. Greet the caller warmly now."
                    }
                }, cts.Token).ConfigureAwait(false);
                continue;
            }

            if (msg["toolCall"] is JsonObject toolCall)
                await HandleToolCallsAsync(geminiWs, toolCall, cts.Token)
                    .ConfigureAwait(false);

            var serverContent = msg["serverContent"] as JsonObject;
            if (serverContent == null) continue;

            // Barge-in: caller interrupted -> clear Twilio audio buffer.
            if (serverContent["interrupted"]?.GetValue<bool>() == true
                && !string.IsNullOrEmpty(_streamSid))
            {
                await GeminiLive.SendJsonAsync(_twilioWs, new JsonObject
                {
                    ["event"] = "clear",
                    ["streamSid"] = _streamSid
                }, cts.Token).ConfigureAwait(false);
            }

            var inputText = (serverContent["inputTranscription"] as JsonObject) is JsonObject inTr
                ? Str(inTr, "text") : null;
            if (!string.IsNullOrWhiteSpace(inputText))
                AppendTranscript("client", inputText.Trim());
            var outputText = (serverContent["outputTranscription"] as JsonObject) is JsonObject outTr
                ? Str(outTr, "text") : null;
            if (!string.IsNullOrWhiteSpace(outputText))
                AppendTranscript("ai", outputText.Trim());

            var parts = (serverContent["modelTurn"] as JsonObject)?["parts"] as JsonArray;
            if (parts != null && !string.IsNullOrEmpty(_streamSid))
            {
                foreach (var part in parts)
                {
                    var b64 = (part as JsonObject)?["inlineData"] is JsonObject inline
                        ? Str(inline, "data") : null;
                    if (string.IsNullOrEmpty(b64)) continue;
                    byte[] pcm24k;
                    try { pcm24k = Convert.FromBase64String(b64); }
                    catch { continue; }
                    var mulaw8k = Pcm24kToMuLaw8k(pcm24k);
                    await GeminiLive.SendJsonAsync(_twilioWs, new JsonObject
                    {
                        ["event"] = "media",
                        ["streamSid"] = _streamSid,
                        ["media"] = new JsonObject
                        {
                            ["payload"] = Convert.ToBase64String(mulaw8k)
                        }
                    }, cts.Token).ConfigureAwait(false);
                }
            }
        }
    }

    private async Task HandleToolCallsAsync(ClientWebSocket geminiWs,
        JsonObject toolCall, CancellationToken ct)
    {
        var calls = toolCall["functionCalls"] as JsonArray;
        if (calls == null || calls.Count == 0) return;
        var responses = new JsonArray();
        foreach (var node in calls)
        {
            if (node is not JsonObject fn) continue;
            var id = Str(fn, "id");
            var name = Str(fn, "name");
            var args = fn["args"] as JsonObject ?? new JsonObject();
            var resultObj = new JsonObject();

            if (name == "create_booking")
            {
                _callerName = Str(args, "caller_name") ?? _callerName ?? "Client";
                _serviceName = Str(args, "service") ?? _serviceName ?? "Service visit";
                var startsAt = Str(args, "starts_at")
                    ?? DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-ddTHH:mm:ssZ");
                var address = Str(args, "address") ?? "";
                var notes = Str(args, "notes") ?? "";
                var booking = _activity.SaveBooking(_tenantId!, new ReceptionistBookingDto
                {
                    Id = DeterministicBookingId(_callSid, _callerName, startsAt, _serviceName),
                    CallerName = _callerName,
                    CallerPhone = _callerPhone ?? "",
                    StartsAt = startsAt,
                    Mode = "ai_phone",
                    Status = "confirmed",
                    Notes = string.IsNullOrWhiteSpace(address)
                        ? (_serviceName + " " + notes).Trim()
                        : (_serviceName + " • " + address + " " + notes).Trim()
                });
                _callStatus = "answered";
                _calendarNote = "Booked: " + startsAt
                    + (string.IsNullOrWhiteSpace(address) ? "" : " • " + address);
                resultObj["ok"] = true;
                resultObj["booking_id"] = booking.Id;
                resultObj["message"] = "Appointment saved successfully.";
                await TrySendSmsConfirmationAsync(_callerPhone,
                    "ServiceApp: Appointment confirmed for " + _callerName
                    + " (" + _serviceName + ") at " + startsAt + ".")
                    .ConfigureAwait(false);
            }
            else if (name == "request_callback")
            {
                _callerName = Str(args, "caller_name") ?? _callerName ?? "Client";
                _serviceName = Str(args, "service") ?? _serviceName ?? "Callback";
                var notes = Str(args, "notes") ?? "";
                _callStatus = "callback";
                _calendarNote = "Callback requested: " + notes;
                resultObj["ok"] = true;
                resultObj["message"] = "Callback request recorded.";
            }
            else if (name == "transfer_to_owner")
            {
                var tenant = _tenants.GetTenant(_tenantId);
                var transferNum = tenant?.Config?.TransferNumber;
                if (!string.IsNullOrWhiteSpace(transferNum))
                {
                    resultObj["ok"] = true;
                    resultObj["message"] = "Owner transfer requested.";
                }
                else
                {
                    resultObj["ok"] = false;
                    resultObj["message"] =
                        "Owner transfer number is not configured; offer a callback instead.";
                }
            }
            responses.Add(new JsonObject
            {
                ["id"] = id,
                ["name"] = name,
                ["response"] = resultObj
            });
        }
        await GeminiLive.SendJsonAsync(geminiWs, new JsonObject
        {
            ["toolResponse"] = new JsonObject
            {
                ["functionResponses"] = responses
            }
        }, ct).ConfigureAwait(false);
    }

    // Same booking tool call replayed in one call -> same id -> upsert.
    public static string DeterministicBookingId(string? callSid,
        string? callerName, string? startsAt, string? service)
    {
        var seed = string.Join("|", callSid ?? "", callerName ?? "",
            startsAt ?? "", service ?? "");
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(seed));
        return new Guid(hash).ToString("D");
    }

    private void AppendTranscript(string speaker, string text)
    {
        lock (_transcriptLock)
        {
            if (_transcript.Count > 0
                && _transcript[^1].Speaker == speaker)
            {
                _transcript[^1].Text = (_transcript[^1].Text + " " + text).Trim();
            }
            else
            {
                _transcript.Add(new ReceptionistTranscriptLineDto
                {
                    Speaker = speaker,
                    Role = speaker == "ai" ? "assistant" : "user",
                    Text = text
                });
            }
        }
    }

    private void PersistCompletedCall()
    {
        if (!_validated || string.IsNullOrWhiteSpace(_tenantId)) return;
        var durationSec = Math.Max(1,
            (int)(DateTime.UtcNow - _startedUtc).TotalSeconds);
        List<ReceptionistTranscriptLineDto> snapshot;
        lock (_transcriptLock) snapshot = _transcript.ToList();
        var summary = string.IsNullOrWhiteSpace(_calendarNote)
            ? ((_callerName ?? "Caller") + " — " + (_serviceName ?? "Phone inquiry"))
            : ((_callerName ?? "Caller") + " — " + (_serviceName ?? "Service")
                + ". " + _calendarNote);
        var call = new ReceptionistCallDto
        {
            Id = string.IsNullOrWhiteSpace(_callSid)
                ? Guid.NewGuid().ToString("D") : _callSid,
            Name = string.IsNullOrWhiteSpace(_callerName)
                ? (_callerPhone ?? "Caller") : _callerName,
            Phone = _callerPhone,
            Service = string.IsNullOrWhiteSpace(_serviceName)
                ? "Phone inquiry" : _serviceName,
            Time = _startedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            DateLabel = _startedUtc.ToString("dd/MM HH:mm"),
            Status = _callStatus,
            Duration = string.Format("{0:00}:{1:00}",
                durationSec / 60, durationSec % 60),
            Summary = summary,
            CalendarNote = _calendarNote,
            Transcript = snapshot
        };
        try { _activity.SaveCall(_tenantId, call, durationSec); }
        catch { /* legacy: log only, never fail the call teardown */ }
    }

    // Legacy Twilio SDK MessageResource.Create == this REST call.
    private async Task TrySendSmsConfirmationAsync(string? toPhone, string body)
    {
        try
        {
            var tenant = _tenants.GetTenant(_tenantId);
            if (tenant?.Config == null || !tenant.Config.SmsConfirmation) return;
            if (string.IsNullOrWhiteSpace(toPhone)) return;
            var sid = _cfg.TwilioAccountSid;
            var token = _cfg.TwilioAuthToken;
            if (string.IsNullOrWhiteSpace(sid) || string.IsNullOrWhiteSpace(token))
                return;
            var from = tenant.TwilioNumber ?? _cfg.DefaultTwilioNumber;
            var http = _httpFactory.CreateClient("twilio");
            using var req = new HttpRequestMessage(HttpMethod.Post,
                "https://api.twilio.com/2010-04-01/Accounts/"
                + Uri.EscapeDataString(sid) + "/Messages.json");
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes(sid + ":" + token)));
            req.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["To"] = toPhone,
                ["From"] = from,
                ["Body"] = body
            });
            using var resp = await http.SendAsync(req).ConfigureAwait(false);
        }
        catch { /* SMS confirmation is best-effort, as legacy */ }
    }

    // ---- Pure C# audio transcoding (legacy, zero native dependencies) ----
    public static byte[] MuLawToPcm16(byte[] mulaw)
    {
        var pcm = new byte[mulaw.Length * 2];
        for (var i = 0; i < mulaw.Length; i++)
        {
            var sample = MuLawDecodeSample(mulaw[i]);
            pcm[i * 2] = (byte)(sample & 0xFF);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
        }
        return pcm;
    }

    public static byte[] Pcm24kToMuLaw8k(byte[] pcm24k)
    {
        var totalSamples24k = pcm24k.Length / 2;
        var outSamples8k = totalSamples24k / 3;
        var mulaw = new byte[outSamples8k];
        for (var i = 0; i < outSamples8k; i++)
        {
            var baseIdx = i * 3 * 2;
            int s0 = (short)(pcm24k[baseIdx] | (pcm24k[baseIdx + 1] << 8));
            int s1 = (short)(pcm24k[baseIdx + 2] | (pcm24k[baseIdx + 3] << 8));
            int s2 = (short)(pcm24k[baseIdx + 4] | (pcm24k[baseIdx + 5] << 8));
            var avg = (short)((s0 + s1 + s2) / 3);
            mulaw[i] = MuLawEncodeSample(avg);
        }
        return mulaw;
    }

    public static short MuLawDecodeSample(byte uVal)
    {
        uVal = (byte)~uVal;
        var sign = uVal & 0x80;
        var exponent = (uVal >> 4) & 0x07;
        var mantissa = uVal & 0x0F;
        var sample = ((mantissa << 3) + 0x84) << exponent;
        sample -= 0x84;
        return (short)(sign != 0 ? -sample : sample);
    }

    public static byte MuLawEncodeSample(short sample)
    {
        const int bias = 0x84;
        const int clip = 32635;
        var sign = (sample >> 8) & 0x80;
        var mag = sign != 0 ? -sample : sample;
        if (mag > clip) mag = clip;
        mag += bias;
        var exponent = 7;
        for (var expMask = 0x4000; (mag & expMask) == 0 && exponent > 0;
            exponent--, expMask >>= 1) { }
        var mantissa = (mag >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }
}
