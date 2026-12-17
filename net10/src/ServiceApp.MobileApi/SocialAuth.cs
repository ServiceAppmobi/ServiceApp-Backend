using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ServiceApp.MobileApi;
public record SocialProfile(string Email, string? FirstName, string? LastName, string? Picture, string? Locale);
// Same verification legacy AccountController did after security fixes:
// Apple JWKS RS256+iss+aud+exp+email_verified, Google tokeninfo iss/aud/
// email_verified/exp, Facebook debug_token app-id+is_valid+expiry then /me.
public class SocialAuth
{
    private readonly LegacyConfig _cfg; private readonly HttpClient _http;
    public SocialAuth(LegacyConfig cfg, HttpClient http) { _cfg = cfg; _http = http; }
    private static byte[] B64Url(string s)
    { s = s.Replace('-','+').Replace('_','/'); return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=')); }
    private static JsonElement Json(string s) => JsonDocument.Parse(s).RootElement.Clone();
    private static string? Str(JsonElement e, string n) =>
        e.TryGetProperty(n, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString() : null;

    public async Task<SocialProfile?> AppleAsync(string token)
    {
        try
        {
            var parts = token.Trim().Split('.'); if (parts.Length != 3) return null;
            var header = Json(Encoding.UTF8.GetString(B64Url(parts[0])));
            if (Str(header,"alg") != "RS256") return null;
            var kid = Str(header,"kid"); if (kid == null) return null;
            var jwks = Json(await _http.GetStringAsync("https://appleid.apple.com/auth/keys"));
            JsonElement? key = null;
            foreach (var k in jwks.GetProperty("keys").EnumerateArray())
                if (Str(k,"kid") == kid) key = k.Clone();
            if (key == null) return null;
            using var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = B64Url(Str(key.Value,"n")!), Exponent = B64Url(Str(key.Value,"e")!) });
            var signed = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
            if (!rsa.VerifyData(signed, B64Url(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return null;
            var payload = Json(Encoding.UTF8.GetString(B64Url(parts[1])));
            if (Str(payload,"iss") != "https://appleid.apple.com") return null;
            var audiences = _cfg.Audiences("AppleAudience");
            if (audiences.Count == 0) audiences.Add("com.izarzadca.bepro");
            if (!audiences.Contains(Str(payload,"aud") ?? "")) return null;
            if (!long.TryParse(Str(payload,"exp"), out var exp) || DateTimeOffset.FromUnixTimeSeconds(exp) <= DateTimeOffset.UtcNow.AddMinutes(-2)) return null;
            if (string.Equals(Str(payload,"email_verified"), "false", StringComparison.OrdinalIgnoreCase)) return null;
            var email = Str(payload,"email"); if (string.IsNullOrWhiteSpace(email)) return null;
            return new SocialProfile(email!, Str(payload,"given_name"), Str(payload,"family_name"), Str(payload,"picture"), Str(payload,"locale"));
        } catch { return null; }
    }
    public async Task<SocialProfile?> GoogleAsync(string token)
    {
        try
        {
            var resp = await _http.GetAsync("https://oauth2.googleapis.com/tokeninfo?id_token=" + Uri.EscapeDataString(token.Trim()));
            if (!resp.IsSuccessStatusCode) return null;
            var info = Json(await resp.Content.ReadAsStringAsync());
            var iss = Str(info,"iss");
            if (iss != "accounts.google.com" && iss != "https://accounts.google.com") return null;
            if (!_cfg.Audiences("GoogleAudience","GoogleAppId").Contains(Str(info,"aud") ?? "")) return null;
            if (!string.Equals(Str(info,"email_verified"), "true", StringComparison.OrdinalIgnoreCase)) return null;
            if (long.TryParse(Str(info,"exp"), out var exp) && DateTimeOffset.FromUnixTimeSeconds(exp) <= DateTimeOffset.UtcNow) return null;
            var email = Str(info,"email"); if (string.IsNullOrWhiteSpace(email)) return null;
            return new SocialProfile(email!, Str(info,"given_name"), Str(info,"family_name"), Str(info,"picture"), Str(info,"locale"));
        } catch { return null; }
    }
    public async Task<SocialProfile?> FacebookAsync(string token)
    {
        token = token.Trim();
        foreach (var (appId, secret) in _cfg.FacebookApps())
        {
            try
            {
                var url = "https://graph.facebook.com/debug_token?input_token=" + Uri.EscapeDataString(token)
                    + "&access_token=" + Uri.EscapeDataString(appId + "|" + secret);
                var resp = await _http.GetAsync(url); if (!resp.IsSuccessStatusCode) continue;
                var data = Json(await resp.Content.ReadAsStringAsync()).GetProperty("data");
                if (Str(data,"is_valid")?.ToLowerInvariant() != "true") continue;
                if (Str(data,"app_id") != appId) continue;
                if (long.TryParse(Str(data,"expires_at"), out var exp) && exp > 0 && DateTimeOffset.FromUnixTimeSeconds(exp) <= DateTimeOffset.UtcNow) continue;
                var meResp = await _http.GetAsync("https://graph.facebook.com/me?fields=email,first_name,last_name,locale,picture.type(large)&access_token=" + Uri.EscapeDataString(token));
                if (!meResp.IsSuccessStatusCode) return null;
                var me = Json(await meResp.Content.ReadAsStringAsync());
                var email = Str(me,"email"); if (string.IsNullOrWhiteSpace(email)) return null;
                string? pic = null;
                if (me.TryGetProperty("picture", out var p) && p.TryGetProperty("data", out var d)) pic = Str(d,"url");
                return new SocialProfile(email!, Str(me,"first_name"), Str(me,"last_name"), pic, Str(me,"locale"));
            } catch { /* next app */ }
        }
        return null;
    }
}
