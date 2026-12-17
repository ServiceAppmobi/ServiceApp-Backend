using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
namespace ServiceApp.MobileApi;
public record TokenClaims(string UserId, string UserName, string AccountTypeId, DateTimeOffset Expires);
// Legacy tokens: opaque OWIN ticket, 12 days, no refresh token. Apps treat the
// token as opaque, so format can differ; legacy-issued tokens will NOT validate
// here (machine-key DataProtector) - cutover needs dual-validation or re-login.
public class TokenService
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(12); // expires_in 1036800
    private readonly LegacyConfig _cfg;
    public TokenService(LegacyConfig cfg) => _cfg = cfg;
    private byte[] Key() => SHA256.HashData(Encoding.UTF8.GetBytes(_cfg.ApiKey ?? "dev-only-change-me"));
    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
    private static byte[] UnB64(string s) { s = s.Replace('-','+').Replace('_','/'); return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=')); }
    public string Issue(string userId, string userName, string accountTypeId, DateTimeOffset? now = null)
    {
        var exp = (now ?? DateTimeOffset.UtcNow).Add(Lifetime).ToUnixTimeSeconds();
        var payload = B64(Encoding.UTF8.GetBytes($"{userId}|{userName}|{accountTypeId}|{exp}"));
        using var h = new HMACSHA256(Key());
        return payload + "." + B64(h.ComputeHash(Encoding.UTF8.GetBytes(payload)));
    }
    public TokenClaims? Validate(string? token, DateTimeOffset? now = null)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var parts = token.Split('.'); if (parts.Length != 2) return null;
        using var h = new HMACSHA256(Key());
        var sig = B64(h.ComputeHash(Encoding.UTF8.GetBytes(parts[0])));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sig), Encoding.UTF8.GetBytes(parts[1]))) return null;
        try {
            var f = Encoding.UTF8.GetString(UnB64(parts[0])).Split('|');
            if (f.Length != 4 || !long.TryParse(f[3], out var exp)) return null;
            var expires = DateTimeOffset.FromUnixTimeSeconds(exp);
            if (expires <= (now ?? DateTimeOffset.UtcNow)) return null;
            return new TokenClaims(f[0], f[1], f[2], expires);
        } catch { return null; }
    }
    // Exact legacy TokenResponse field names (Newtonsoft camelCase + explicit).
    public JsonObject Response(string userId, string userName, string accountTypeId,
        string? firstName = null, string? lastName = null, string? email = null,
        string? profileImage = null, string? locale = null)
    {
        var now = DateTimeOffset.UtcNow;
        return new JsonObject {
            ["access_token"] = Issue(userId, userName, accountTypeId, now),
            ["token_type"] = "bearer",
            ["expires_in"] = "1036800",
            ["userName"] = userName,
            ["accountTypeId"] = accountTypeId ?? "",
            [".issued"] = now.UtcDateTime.ToString("R"),
            [".expires"] = now.Add(Lifetime).UtcDateTime.ToString("R"),
            ["firstName"] = firstName, ["lastName"] = lastName, ["email"] = email,
            ["profileImage"] = profileImage, ["locale"] = locale };
    }
}
