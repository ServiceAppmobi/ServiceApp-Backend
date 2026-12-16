namespace ServiceApp.MobileApi;
public static class Auth
{
    // Same env/config name as legacy Web.config appSettings "Api-Key".
    public static bool HasAppKey(HttpRequest req)
    {
        var expected = Environment.GetEnvironmentVariable("Api-Key");
        if (string.IsNullOrEmpty(expected)) return false;
        return req.Headers.TryGetValue("Api-Key", out var v) && v == expected;
    }
}
