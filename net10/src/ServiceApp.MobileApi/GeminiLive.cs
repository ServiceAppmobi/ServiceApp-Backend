using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace ServiceApp.MobileApi;

// Stage 5B: Gemini Live helper, ported from legacy GeminiLiveHelper
// (main): same model, endpoints, config key names (GeminiApiKey /
// GEMINI_API_KEY, ReceptionistDefaultVoice), system instruction, greeting
// rules, ephemeral-token request/response, voice-preview synthesis and
// WAV wrapping. No secret values in code; the API key is only sent to
// Google's endpoint as legacy did.

public interface IGeminiLiveClient
{
    Task<ReceptionistLiveTokenResponse> CreateEphemeralTokenAsync(ReceptionistConfig? cfg);
    Task<byte[]> SynthesizePreviewWavAsync(string? voiceName, string? languageCode,
        string? textToSpeak);
}

public static class GeminiLive
{
    public const string LiveModel = "gemini-4-live";
    public const string LiveWebSocketBaseUrl =
        "wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.v1beta.GenerativeService.BidiGenerateContent";
    public const string EphemeralTokenEndpoint =
        "https://generativelanguage.googleapis.com/v1beta/auth_tokens";

    // Standard greeting when the owner left the greeting field empty.
    // Names no company or service, in the selected language (legacy rule).
    public static string StandardGreeting(string? language)
    {
        var lang = (language ?? "").Trim().ToLowerInvariant();
        if (lang.StartsWith("pt")) return "Olá, obrigado por ligar. Como posso ajudar?";
        if (lang.StartsWith("es")) return "Hola, gracias por llamar. ¿En qué puedo ayudarle?";
        if (lang.StartsWith("fr")) return "Bonjour, merci de votre appel. Comment puis-je vous aider ?";
        if (lang.StartsWith("pl")) return "Dzień dobry, dziękuję za telefon. W czym mogę pomóc?";
        if (lang.StartsWith("de")) return "Guten Tag, vielen Dank für Ihren Anruf. Wie kann ich Ihnen helfen?";
        if (lang.StartsWith("it")) return "Buongiorno, grazie per aver chiamato. Come posso aiutarla?";
        if (lang.StartsWith("nl")) return "Goedendag, bedankt voor uw telefoontje. Waarmee kan ik u helpen?";
        return "Hello, thank you for calling. How can I help you?";
    }

    // Owner greeting, or empty when unset / still an old built-in default
    // that named ServiceApp (treated as not provided). Legacy exact list.
    public static string EffectiveGreeting(ReceptionistConfig? cfg)
    {
        var text = cfg == null ? "" : (cfg.GreetingText ?? "").Trim();
        if (text == "Hello, thank you for calling ServiceApp. How can I help you today?"
            || text == "Hello, you've reached ServiceApp. How can I help you and what appointment time works best?"
            || text == "Dzień dobry, dodzwoniłeś się do ServiceApp. W czym mogę pomóc i jaki termin wizyty zapisać?")
            return "";
        return text;
    }

    public static string BuildSystemInstruction(ReceptionistConfig? cfg)
    {
        cfg ??= ReceptionistConfig.CreateDefault();
        var name = string.IsNullOrWhiteSpace(cfg.ReceptionistName)
            ? "Sofia" : cfg.ReceptionistName.Trim();
        var sb = new StringBuilder();
        sb.AppendLine("You are " + name + ", a warm, natural, human-sounding phone receptionist.");
        sb.AppendLine("VOICE & DELIVERY RULES:");
        sb.AppendLine("- Speak naturally like a real friendly human receptionist, never robotic or overly formal.");
        sb.AppendLine("- Keep every reply concise (1 to 2 short sentences) so the phone conversation flows smoothly.");
        sb.AppendLine("- Automatically match the caller's language (Portuguese, Spanish, English, or Polish).");
        sb.AppendLine("- Use natural conversational phrasing, brief acknowledgements (e.g. 'Claro', 'Of course', 'Oczywiście'), and never read out bullet points or markdown.");
        sb.AppendLine("- If the caller interrupts you, stop immediately and respond to what they just said.");
        sb.AppendLine();
        sb.AppendLine("CONVERSATION GOALS:");
        var ownerGreeting = EffectiveGreeting(cfg);
        if (!string.IsNullOrWhiteSpace(ownerGreeting))
            sb.AppendLine("1. Greet the caller with exactly this owner-provided greeting, word for word: \"" + ownerGreeting + "\"");
        else
            sb.AppendLine("1. Greet the caller with a standard greeting in the caller's language, e.g. \"Hello, thank you for calling. How can I help you?\" Do NOT name or invent any company, business or service in the greeting.");
        sb.AppendLine("2. Ask for their name and what service or issue they need help with.");
        if (cfg.BookingEnabled)
        {
            sb.AppendLine("3. Ask whether they want to book an appointment or receive a callback.");
            sb.AppendLine("4. If booking: ask for their preferred date/time and street address, then call the create_booking tool and confirm naturally.");
        }
        else
        {
            sb.AppendLine("3. Let them know you will take a message for a callback, then call the request_callback tool.");
        }
        sb.AppendLine("5. If the caller has an urgent matter or explicitly asks to speak directly with the owner and a transfer number is available, call transfer_to_owner.");
        sb.AppendLine();
        sb.AppendLine("BUSINESS DETAILS:");
        if (!string.IsNullOrWhiteSpace(cfg.OwnerName)) sb.AppendLine("- Owner: " + cfg.OwnerName);
        if (!string.IsNullOrWhiteSpace(cfg.ServicesText)) sb.AppendLine("- Services: " + cfg.ServicesText);
        if (!string.IsNullOrWhiteSpace(cfg.PricingText)) sb.AppendLine("- Pricing: " + cfg.PricingText);
        if (!string.IsNullOrWhiteSpace(cfg.HoursText)) sb.AppendLine("- Working Hours: " + cfg.HoursText);
        if (!string.IsNullOrWhiteSpace(cfg.AcceptedLanguages)) sb.AppendLine("- Accepted Languages: " + cfg.AcceptedLanguages);
        if (cfg.VisitDurationMinutes > 0) sb.AppendLine("- Standard Visit Duration: " + cfg.VisitDurationMinutes + " minutes");
        if (!string.IsNullOrWhiteSpace(cfg.FactsText)) sb.AppendLine("- Additional Notes: " + cfg.FactsText);
        return sb.ToString();
    }

    private static JsonObject Tool(string name, string description,
        (string Name, string? Description)[] properties, string[]? required = null)
    {
        var props = new JsonObject();
        foreach (var (propName, propDescription) in properties)
        {
            var prop = new JsonObject { ["type"] = "STRING" };
            if (propDescription != null) prop["description"] = propDescription;
            props[propName] = prop;
        }
        var parameters = new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = props
        };
        if (required != null)
        {
            var req = new JsonArray();
            foreach (var r in required) req.Add(r);
            parameters["required"] = req;
        }
        return new JsonObject
        {
            ["name"] = name,
            ["description"] = description,
            ["parameters"] = parameters
        };
    }

    public static JsonObject BuildLiveSetupPayload(ReceptionistConfig? cfg,
        bool includeTools, string? defaultVoice = null)
    {
        cfg ??= ReceptionistConfig.CreateDefault();
        var voiceName = string.IsNullOrWhiteSpace(cfg.VoiceName)
            ? (string.IsNullOrWhiteSpace(defaultVoice) ? "Aoede" : defaultVoice.Trim())
            : cfg.VoiceName.Trim();
        var speechConfig = new JsonObject
        {
            ["voiceConfig"] = new JsonObject
            {
                ["prebuiltVoiceConfig"] = new JsonObject { ["voiceName"] = voiceName }
            }
        };
        if (!string.IsNullOrWhiteSpace(cfg.VoiceLanguage))
            speechConfig["languageCode"] = cfg.VoiceLanguage.Trim();

        var setup = new JsonObject
        {
            ["model"] = "models/" + LiveModel,
            ["generationConfig"] = new JsonObject
            {
                ["responseModalities"] = new JsonArray("AUDIO"),
                ["speechConfig"] = speechConfig
            },
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray(new JsonObject
                    { ["text"] = BuildSystemInstruction(cfg) })
            },
            ["inputAudioTranscription"] = new JsonObject(),
            ["outputAudioTranscription"] = new JsonObject()
        };
        if (includeTools)
        {
            setup["tools"] = new JsonArray(new JsonObject
            {
                ["functionDeclarations"] = new JsonArray(
                    Tool("create_booking",
                        "Books a service appointment once the caller has given their name, service needed, preferred date/time, and address.",
                        new (string, string?)[]
                        {
                            ("caller_name", "Caller full name"),
                            ("service", "Requested service or problem description"),
                            ("starts_at", "Requested date and time in ISO-8601 or clear readable form"),
                            ("address", "Street address for the visit"),
                            ("notes", "Extra notes")
                        },
                        new[] { "caller_name", "service", "starts_at" }),
                    Tool("request_callback",
                        "Records a callback request when the caller prefers the specialist to call them back.",
                        new (string, string?)[]
                        {
                            ("caller_name", null), ("service", null), ("notes", null)
                        },
                        new[] { "caller_name", "service" }),
                    Tool("transfer_to_owner",
                        "Transfers an urgent call directly to the business owner.",
                        new (string, string?)[] { ("reason", null) }))
            });
        }
        return new JsonObject { ["setup"] = setup };
    }

    // WebSocket.SendAsync is not safe for concurrent callers; the Twilio
    // bridge sends on the Gemini socket from two pumps (media + greeting /
    // tool responses). Serialise per socket (legacy had this race).
    private static readonly ConditionalWeakTable<WebSocket, SemaphoreSlim> SendLocks = new();
    public static async Task SendJsonAsync(WebSocket ws, JsonObject payload,
        CancellationToken ct)
    {
        var gate = SendLocks.GetValue(ws, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var bytes = Encoding.UTF8.GetBytes(payload.ToJsonString());
            await ws.SendAsync(new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
        }
        finally { gate.Release(); }
    }

    public static async Task<string?> ReceiveTextMessageAsync(WebSocket ws,
        byte[] buffer, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct)
                .ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            ms.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    public static byte[] WrapPcm16AsWav(byte[] pcmData, int sampleRate,
        short channels, short bitsPerSample)
    {
        using var ms = new MemoryStream(44 + pcmData.Length);
        using var bw = new BinaryWriter(ms);
        var byteRate = sampleRate * channels * (bitsPerSample / 8);
        var blockAlign = (short)(channels * (bitsPerSample / 8));
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + pcmData.Length);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write(bitsPerSample);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(pcmData.Length);
        bw.Write(pcmData);
        bw.Flush();
        return ms.ToArray();
    }
}

public class GeminiLiveClient : IGeminiLiveClient
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly LegacyConfig _cfg;
    private readonly Func<DateTime> _utcNow;

    public GeminiLiveClient(IHttpClientFactory httpFactory, LegacyConfig cfg,
        Func<DateTime>? utcNow = null)
    {
        _httpFactory = httpFactory; _cfg = cfg;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    private string RequireApiKey() =>
        _cfg.GeminiApiKey
        ?? throw new InvalidOperationException(
            "GeminiApiKey is not configured on the backend.");

    // Legacy: POST /v1beta/auth_tokens, uses=1, 15 min expiry, 2 min to
    // start the session. Response DTO field names/order unchanged.
    public async Task<ReceptionistLiveTokenResponse> CreateEphemeralTokenAsync(
        ReceptionistConfig? cfg)
    {
        var apiKey = RequireApiKey();
        cfg ??= ReceptionistConfig.CreateDefault();
        var expireUtc = _utcNow().AddMinutes(15);
        var newSessionExpireUtc = _utcNow().AddMinutes(2);
        var payload = new JsonObject
        {
            ["uses"] = 1,
            ["expireTime"] = expireUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["newSessionExpireTime"] = newSessionExpireUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
        };
        var http = _httpFactory.CreateClient("gemini");
        using var req = new HttpRequestMessage(HttpMethod.Post,
            GeminiLive.EphemeralTokenEndpoint + "?key=" + Uri.EscapeDataString(apiKey));
        req.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8,
            "application/json");
        using var resp = await http.SendAsync(req).ConfigureAwait(false);
        var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(
                "Gemini ephemeral token request failed: " + (int)resp.StatusCode);
        string? tokenName = null;
        try
        {
            var json = JsonNode.Parse(body) as JsonObject;
            tokenName = json?["name"]?.GetValue<string>()
                ?? json?["token"]?.GetValue<string>();
        }
        catch { tokenName = null; }
        var voiceName = string.IsNullOrWhiteSpace(cfg.VoiceName)
            ? "Aoede" : cfg.VoiceName.Trim();
        var voiceLang = string.IsNullOrWhiteSpace(cfg.VoiceLanguage)
            ? "pt-BR" : cfg.VoiceLanguage.Trim();
        return new ReceptionistLiveTokenResponse
        {
            Token = tokenName,
            Model = "models/" + GeminiLive.LiveModel,
            VoiceName = voiceName,
            VoiceLanguage = voiceLang,
            WebSocketUrl = "wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.v1beta.GenerativeService.BidiGenerateContentConstrained?access_token="
                + Uri.EscapeDataString(tokenName ?? ""),
            SystemInstruction = GeminiLive.BuildSystemInstruction(cfg),
            ExpiresAt = expireUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
        };
    }

    // Legacy: short Gemini Live session speaking exactly the given line,
    // 24 kHz PCM16 wrapped as WAV; 15 s overall timeout.
    public async Task<byte[]> SynthesizePreviewWavAsync(string? voiceName,
        string? languageCode, string? textToSpeak)
    {
        var apiKey = RequireApiKey();
        var cfg = ReceptionistConfig.CreateDefault();
        cfg.VoiceName = string.IsNullOrWhiteSpace(voiceName) ? "Aoede" : voiceName.Trim();
        cfg.VoiceLanguage = string.IsNullOrWhiteSpace(languageCode)
            ? "pt-BR" : languageCode.Trim();
        var promptText = string.IsNullOrWhiteSpace(textToSpeak)
            ? GeminiLive.StandardGreeting(cfg.VoiceLanguage) : textToSpeak.Trim();

        using var ws = new ClientWebSocket();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var uri = new Uri(GeminiLive.LiveWebSocketBaseUrl
            + "?key=" + Uri.EscapeDataString(apiKey));
        await ws.ConnectAsync(uri, cts.Token).ConfigureAwait(false);

        var setup = GeminiLive.BuildLiveSetupPayload(cfg, false,
            _cfg.ReceptionistDefaultVoice);
        setup["setup"]!["systemInstruction"]!["parts"]![0]!["text"] =
            "You are a warm, natural human receptionist. Speak ONLY the exact greeting line the user gives you, with natural human warmth and pacing. Do not add any extra commentary.";
        await GeminiLive.SendJsonAsync(ws, setup, cts.Token).ConfigureAwait(false);

        using var pcmOut = new MemoryStream();
        var sentPrompt = false;
        var buffer = new byte[32768];
        while (ws.State == WebSocketState.Open && !cts.IsCancellationRequested)
        {
            var msg = await GeminiLive.ReceiveTextMessageAsync(ws, buffer, cts.Token)
                .ConfigureAwait(false);
            if (msg == null) break;
            JsonObject? json;
            try { json = JsonNode.Parse(msg) as JsonObject; }
            catch { continue; }
            if (json == null) continue;
            if (!sentPrompt && json["setupComplete"] != null)
            {
                sentPrompt = true;
                await GeminiLive.SendJsonAsync(ws, new JsonObject
                {
                    ["realtimeInput"] = new JsonObject
                    {
                        ["text"] = "Please say this greeting warmly and naturally: " + promptText
                    }
                }, cts.Token).ConfigureAwait(false);
                continue;
            }
            var serverContent = json["serverContent"] as JsonObject;
            if (serverContent != null)
            {
                var parts = (serverContent["modelTurn"] as JsonObject)?["parts"] as JsonArray;
                if (parts != null)
                {
                    foreach (var part in parts)
                    {
                        var b64 = (part as JsonObject)?["inlineData"] is JsonObject inline
                            ? inline["data"]?.GetValue<string>() : null;
                        if (!string.IsNullOrEmpty(b64))
                        {
                            var chunk = Convert.FromBase64String(b64);
                            pcmOut.Write(chunk, 0, chunk.Length);
                        }
                    }
                }
                if (serverContent["turnComplete"]?.GetValue<bool>() == true
                    && pcmOut.Length > 0)
                    break;
            }
        }
        try
        {
            if (ws.State == WebSocketState.Open)
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done",
                    CancellationToken.None).ConfigureAwait(false);
        }
        catch { }
        return GeminiLive.WrapPcm16AsWav(pcmOut.ToArray(), 24000, 1, 16);
    }
}
