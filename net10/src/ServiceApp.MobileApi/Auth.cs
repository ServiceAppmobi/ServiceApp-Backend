namespace ServiceApp.MobileApi;
public static class Auth
{
    // Legacy: global ApiKeyAuthorize filter on all Web API actions when
    // ValidateApiKey=true, including AllowAnonymous actions. /Token is exempt.
    public static bool HasAppKey(HttpRequest req, LegacyConfig cfg)
    {
        if (!cfg.ValidateApiKey) return true;
        var expected = cfg.ApiKey;
        if (string.IsNullOrEmpty(expected)) return false;
        return req.Headers.TryGetValue("Api-Key", out var v) && v.Count > 0 && v[0] == expected;
    }
    public static string? Bearer(HttpRequest req)
    {
        if (!req.Headers.TryGetValue("Authorization", out var v)) return null;
        var s = v.FirstOrDefault() ?? "";
        while (s.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) s = s[7..].Trim();
        return string.IsNullOrWhiteSpace(s) ? null : s;
    }
}
