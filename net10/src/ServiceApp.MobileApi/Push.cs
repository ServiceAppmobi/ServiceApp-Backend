using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace ServiceApp.MobileApi;

// Stage 5A push sending: port of legacy PushNotificationAdapter.SendPush.
// Same config key names as legacy Web.config appSettings (see LegacyConfig):
// googleSenderAuthToken / googleSenderId (Android), apnsEnviroment /
// apnsCertyficateFilePath / apnsCertyficatePassword (iOS, legacy spellings),
// firebaseAppFilePath (Firebase service-account file). No secret values here.
//
// Transport notes: legacy used PushSharp (GCM/FCM legacy API + APNs binary).
// Google shut the FCM legacy HTTP API down in 2024 and Apple shut the APNs
// binary protocol down in 2021, so the same credentials are used over the
// current transports instead: FCM HTTP v1 with the firebaseAppFilePath
// service account (preferred), falling back to the legacy server-key request
// shape when only googleSenderAuthToken is configured, and APNs HTTP/2 with
// the same .p12 certificate. Device platform values are the legacy CRM
// option values: iOS=100000000, Android=100000001, Windows=1000000002.
//
// Sending never throws into the order flow: every device gets a result and
// the endpoint response keeps the legacy {sendPushResult, deviceRegistrations}
// shape. Handles/tokens are never echoed in results or errors.
public enum PushActionType
{
    None = 0,
    // Legacy enum member names (payload "action" values the apps route on).
    ProviderServicePending,
    ProviderServiceRating,
}

public record PushDevice(string? DeviceId, string? Handle, int Platform, bool IsActive)
{
    public const int PlatformIos = 100000000;
    public const int PlatformAndroid = 100000001;
    public const int PlatformWindows = 1000000002; // legacy value, kept as-is

    public static PushDevice FromJson(JsonObject device) => new(
        device["deviceId"]?.GetValue<string>(),
        device["handle"]?.GetValue<string>(),
        device["platform"]?.GetValue<int>() ?? 0,
        device["isActive"]?.GetValue<bool>() ?? false);
}

public record PushDeviceResult(string? DeviceId, int Platform, bool Success, string? Error);
public record PushSendResult(int Sent, int Failed, List<PushDeviceResult> Results)
{
    public JsonObject ToJson() => new()
    {
        ["sent"] = Sent,
        ["failed"] = Failed,
        ["results"] = new JsonArray(Results.Select(r => (JsonNode)new JsonObject
        {
            ["deviceId"] = r.DeviceId,
            ["platform"] = r.Platform,
            ["success"] = r.Success,
            ["error"] = r.Error,
        }).ToArray()),
    };
}

public interface IPushSender
{
    Task<PushSendResult> SendPushAsync(IReadOnlyList<PushDevice> devices, string message,
        PushActionType action = PushActionType.None, string? actionId = null);
}

public class PushNotificationSender : IPushSender
{
    private readonly HttpClient _http;
    private readonly LegacyConfig _cfg;
    private readonly Func<string, string?> _readFile;
    private readonly Func<DateTimeOffset> _utcNow;
    private string? _fcmAccessToken;
    private DateTimeOffset _fcmAccessTokenExpires;

    public PushNotificationSender(HttpClient http, LegacyConfig cfg)
        : this(http, cfg, null, null) { }

    // Test seams: file contents (service account / cert path resolution is
    // still exercised through ResolvePath) and clock.
    public PushNotificationSender(HttpClient http, LegacyConfig cfg,
        Func<string, string?>? readFile, Func<DateTimeOffset>? utcNow)
    {
        _http = http;
        _cfg = cfg;
        _readFile = readFile ?? (path =>
        {
            var resolved = ResolvePath(path);
            return resolved != null && File.Exists(resolved)
                ? File.ReadAllText(resolved) : null;
        });
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    // Legacy paths were app-root relative ("/content/service-firebase.json",
    // "/content/push-cert-Prop2022.p12"). Accept the value as-is when it
    // exists, otherwise resolve it under the app base directory.
    public static string? ResolvePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var p = path.Trim();
        if (File.Exists(p)) return p;
        var underBase = Path.Combine(AppContext.BaseDirectory,
            p.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(underBase) ? underBase : p;
    }

    public async Task<PushSendResult> SendPushAsync(IReadOnlyList<PushDevice> devices,
        string message, PushActionType action = PushActionType.None, string? actionId = null)
    {
        var results = new List<PushDeviceResult>();
        foreach (var device in devices)
        {
            if (!device.IsActive || string.IsNullOrWhiteSpace(device.Handle))
            {
                results.Add(new(device.DeviceId, device.Platform, false, "inactive_device"));
                continue;
            }
            try
            {
                var error = device.Platform switch
                {
                    PushDevice.PlatformAndroid =>
                        await SendAndroidAsync(device.Handle.Trim(), message, action, actionId),
                    PushDevice.PlatformIos =>
                        await SendIosAsync(device.Handle.Trim(), message, action, actionId),
                    _ => "unsupported_platform",
                };
                results.Add(new(device.DeviceId, device.Platform, error == null, error));
            }
            catch (Exception ex)
            {
                // Provider/network failure for one device must not fail the
                // order request or the remaining devices.
                results.Add(new(device.DeviceId, device.Platform, false,
                    "push_send_failed:" + ex.GetType().Name));
            }
        }
        return new(results.Count(r => r.Success), results.Count(r => !r.Success), results);
    }

    private static Dictionary<string, string> Data(string message, PushActionType action,
        string? actionId)
    {
        var data = new Dictionary<string, string> { ["message"] = message };
        if (action != PushActionType.None) data["action"] = action.ToString();
        if (!string.IsNullOrWhiteSpace(actionId)) data["id"] = actionId;
        return data;
    }

    // ---- Android: FCM HTTP v1 (service account) or legacy server key ----
    private async Task<string?> SendAndroidAsync(string token, string message,
        PushActionType action, string? actionId)
    {
        var serviceAccountJson = _cfg.FirebaseAppFilePath == null
            ? null : _readFile(_cfg.FirebaseAppFilePath);
        if (!string.IsNullOrWhiteSpace(serviceAccountJson))
            return await SendFcmV1Async(serviceAccountJson, token, message, action, actionId);
        if (!string.IsNullOrWhiteSpace(_cfg.GoogleSenderAuthToken))
            return await SendFcmLegacyAsync(token, message, action, actionId);
        return "push_not_configured";
    }

    private async Task<string?> SendFcmV1Async(string serviceAccountJson, string token,
        string message, PushActionType action, string? actionId)
    {
        string projectId, clientEmail, privateKey;
        try
        {
            using var doc = JsonDocument.Parse(serviceAccountJson);
            projectId = doc.RootElement.GetProperty("project_id").GetString() ?? "";
            clientEmail = doc.RootElement.GetProperty("client_email").GetString() ?? "";
            privateKey = doc.RootElement.GetProperty("private_key").GetString() ?? "";
        }
        catch { return "firebase_credentials_invalid"; }
        if (projectId.Length == 0 || clientEmail.Length == 0 || privateKey.Length == 0)
            return "firebase_credentials_invalid";

        var accessToken = await FcmAccessTokenAsync(clientEmail, privateKey);
        if (accessToken == null) return "firebase_auth_failed";

        var payload = new JsonObject
        {
            ["message"] = new JsonObject
            {
                ["token"] = token,
                ["notification"] = new JsonObject
                {
                    ["title"] = "ServiceApp",
                    ["body"] = message,
                },
                ["data"] = new JsonObject(Data(message, action, actionId)
                    .Select(kv => new KeyValuePair<string, JsonNode?>(kv.Key, kv.Value))),
            },
        };
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(projectId)}/messages:send");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        req.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        using var resp = await _http.SendAsync(req);
        if (resp.IsSuccessStatusCode) return null;
        var body = await resp.Content.ReadAsStringAsync();
        return "fcm_http_" + (int)resp.StatusCode + ProviderErrorCode(body);
    }

    // OAuth2 service-account flow (RS256 JWT -> access token), scope
    // firebase.messaging. Token cached until shortly before expiry.
    private async Task<string?> FcmAccessTokenAsync(string clientEmail, string privateKeyPem)
    {
        if (_fcmAccessToken != null && _utcNow() < _fcmAccessTokenExpires.AddMinutes(-1))
            return _fcmAccessToken;
        string jwt;
        try
        {
            var now = _utcNow().ToUnixTimeSeconds();
            var header = B64Url(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
            var claims = B64Url(Encoding.UTF8.GetBytes(new JsonObject
            {
                ["iss"] = clientEmail,
                ["scope"] = "https://www.googleapis.com/auth/firebase.messaging",
                ["aud"] = "https://oauth2.googleapis.com/token",
                ["iat"] = now,
                ["exp"] = now + 3600,
            }.ToJsonString()));
            using var rsa = RSA.Create();
            rsa.ImportFromPem(privateKeyPem);
            var signature = rsa.SignData(Encoding.ASCII.GetBytes(header + "." + claims),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            jwt = header + "." + claims + "." + B64Url(signature);
        }
        catch { return null; }

        using var resp = await _http.PostAsync("https://oauth2.googleapis.com/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = jwt,
            }));
        if (!resp.IsSuccessStatusCode) return null;
        try
        {
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            _fcmAccessToken = doc.RootElement.GetProperty("access_token").GetString();
            var expiresIn = doc.RootElement.TryGetProperty("expires_in", out var e)
                && e.ValueKind == JsonValueKind.Number ? e.GetInt32() : 3600;
            _fcmAccessTokenExpires = _utcNow().AddSeconds(expiresIn);
            return _fcmAccessToken;
        }
        catch { return null; }
    }

    // Legacy FCM server-key request (googleSenderAuthToken), kept for servers
    // without the service-account file. Google retired this endpoint in 2024;
    // firebaseAppFilePath is the supported route.
    private async Task<string?> SendFcmLegacyAsync(string token, string message,
        PushActionType action, string? actionId)
    {
        var payload = new JsonObject
        {
            ["to"] = token,
            ["notification"] = new JsonObject
            {
                ["title"] = "ServiceApp",
                ["body"] = message,
            },
            ["data"] = new JsonObject(Data(message, action, actionId)
                .Select(kv => new KeyValuePair<string, JsonNode?>(kv.Key, kv.Value))),
        };
        using var req = new HttpRequestMessage(HttpMethod.Post,
            "https://fcm.googleapis.com/fcm/send");
        req.Headers.TryAddWithoutValidation("Authorization",
            "key=" + _cfg.GoogleSenderAuthToken);
        req.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        using var resp = await _http.SendAsync(req);
        if (!resp.IsSuccessStatusCode) return "fcm_http_" + (int)resp.StatusCode;
        try
        {
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var results = doc.RootElement.GetProperty("results");
            if (results.GetArrayLength() > 0
                && results[0].TryGetProperty("error", out var error))
                return "fcm_" + (error.GetString() ?? "error");
            return null;
        }
        catch { return null; } // 200 with unparsable body: legacy treated as sent
    }

    // ---- iOS: APNs HTTP/2 with the legacy .p12 certificate ----
    private async Task<string?> SendIosAsync(string deviceToken, string message,
        PushActionType action, string? actionId)
    {
        var certPath = ResolvePath(_cfg.ApnsCertificateFilePath);
        if (certPath == null || !File.Exists(certPath)) return "push_not_configured";
        X509Certificate2 cert;
        try
        {
            cert = X509CertificateLoader.LoadPkcs12FromFile(certPath,
                _cfg.ApnsCertificatePassword,
                X509KeyStorageFlags.EphemeralKeySet);
        }
        catch { return "apns_certificate_invalid"; }

        var sandbox = (_cfg.ApnsEnvironment ?? "").Contains("sand", StringComparison.OrdinalIgnoreCase)
            || (_cfg.ApnsEnvironment ?? "").Contains("dev", StringComparison.OrdinalIgnoreCase);
        var host = sandbox ? "api.sandbox.push.apple.com" : "api.push.apple.com";
        var payload = new JsonObject
        {
            ["aps"] = new JsonObject
            {
                ["alert"] = new JsonObject
                {
                    ["title"] = "ServiceApp",
                    ["body"] = message,
                },
                ["sound"] = "default",
            },
        };
        foreach (var kv in Data(message, action, actionId)) payload[kv.Key] = kv.Value;

        using var handler = new HttpClientHandler();
        handler.ClientCertificates.Add(cert);
        using var client = new HttpClient(handler);
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://{host}/3/device/{Uri.EscapeDataString(deviceToken)}")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
        };
        req.Headers.TryAddWithoutValidation("apns-push-type", "alert");
        req.Headers.TryAddWithoutValidation("apns-topic", _cfg.ApnsTopic);
        req.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        using var resp = await client.SendAsync(req);
        if (resp.IsSuccessStatusCode) return null;
        var body = await resp.Content.ReadAsStringAsync();
        return "apns_http_" + (int)resp.StatusCode + ProviderErrorCode(body);
    }

    // Extract only the provider's error code/reason (never echo the body,
    // which can contain the device token).
    private static string ProviderErrorCode(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("reason", out var reason)
                && reason.ValueKind == JsonValueKind.String)
                return ":" + reason.GetString();
            if (root.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.String) return ":" + error.GetString();
                if (error.ValueKind == JsonValueKind.Object
                    && error.TryGetProperty("status", out var status)
                    && status.ValueKind == JsonValueKind.String)
                    return ":" + status.GetString();
            }
        }
        catch { }
        return "";
    }

    private static string B64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
