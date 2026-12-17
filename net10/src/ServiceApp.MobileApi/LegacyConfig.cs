namespace ServiceApp.MobileApi;
// Same config key names as legacy Web.config appSettings/connectionStrings.
// Values come from environment/configuration only; never commit secret values.
public class LegacyConfig
{
    private readonly IConfiguration _cfg;
    public LegacyConfig(IConfiguration cfg) => _cfg = cfg;
    private string? Get(params string[] names)
    {
        foreach (var n in names)
        {
            var v = _cfg[n] ?? Environment.GetEnvironmentVariable(n);
            if (!string.IsNullOrWhiteSpace(v) && !v.Contains("REPLACE_ON_SERVER") && !v.Trim().StartsWith("__")) return v;
        }
        return null;
    }
    public string? ApiKey => Get("Api-Key");
    public bool ValidateApiKey => bool.TryParse(Get("ValidateApiKey"), out var b) ? b : true;
    // Legacy connection string names; CI/deploy env aliases map onto them.
    public string? DefaultConnection => Get("ConnectionStrings:DefaultConnection", "DefaultConnection", "SQL_CONNECTION_STRING");
    public string? MicrosoftDynamicsCRM => Get("ConnectionStrings:MicrosoftDynamicsCRM", "MicrosoftDynamicsCRM", "CRM_CONNECTION_STRING");
    // Legacy ReceptionistController.GetStripeKey(): same names, same order,
    // placeholders ignored (Get filters REPLACE_ON_SERVER / __...).
    public string? StripeAccount => Get("Stripe_Account", "Stripe_Secret_Key", "StripeSecretKey",
        "STRIPE_SECRET_KEY", "Stripe_Api_Key")?.Trim();
    public string? StripeWebhookSecret => Get("Stripe_Webhook_Secret", "STRIPE_WEBHOOK_SECRET")?.Trim();
    public string? GoogleApiKey => Get("GoogleAPIkey"); // legacy appSettings name (geocoding/Places)
    // Legacy PushNotificationAdapter appSettings, exact names incl. the
    // legacy misspellings (apnsEnviroment / apnsCertyficate*). The correctly
    // spelled apnsCertificatePassword is accepted only as a fallback.
    public string? GoogleSenderAuthToken => Get("googleSenderAuthToken")?.Trim();
    public string? GoogleSenderId => Get("googleSenderId")?.Trim();
    public string? ApnsEnvironment => Get("apnsEnviroment", "apnsEnvironment")?.Trim();
    public string? ApnsCertificateFilePath =>
        Get("apnsCertyficateFilePath", "apnsCertificateFilePath")?.Trim();
    public string? ApnsCertificatePassword =>
        Get("apnsCertyficatePassword", "apnsCertificatePassword");
    public string? FirebaseAppFilePath => Get("firebaseAppFilePath")?.Trim();
    // APNs topic = app bundle id. Legacy had no separate appSetting for it
    // (PushSharp config in code); reuse the Apple audience already configured
    // for Sign in with Apple, defaulting to the legacy bundle id.
    public string ApnsTopic => Get("apnsTopic", "AppleAudience")?.Trim()
        is { Length: > 0 } topic ? topic : "com.izarzadca.bepro";
    public string? TwilioPhoneNumber => Get("TwilioPhoneNumber")?.Trim();
    // Stage 5B Receptionist voice/Twilio: same appSettings names as legacy
    // (GeminiLiveHelper.GetGeminiApiKey also accepts GEMINI_API_KEY).
    public string? GeminiApiKey => Get("GeminiApiKey", "GEMINI_API_KEY")?.Trim();
    public string? TwilioAccountSid => Get("TwilioAccountSid")?.Trim();
    public string? TwilioAuthToken => Get("TwilioAuthToken")?.Trim();
    public string? HostUrl => Get("HostUrl")?.Trim();
    public string? ReceptionistDefaultVoice => Get("ReceptionistDefaultVoice")?.Trim();
    // Legacy ReceptionistStore.DefaultTwilioNumber().
    public string DefaultTwilioNumber =>
        string.IsNullOrWhiteSpace(TwilioPhoneNumber) ? "+19546338254" : TwilioPhoneNumber;
    public List<string> Audiences(params string[] keys)
    {
        var result = new List<string>();
        foreach (var k in keys) { var v = Get(k); if (v == null) continue;
            result.AddRange(v.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)); }
        return result;
    }
    public IEnumerable<(string,string)> FacebookApps()
    {
        foreach (var (idKey, secretKey) in new[]{("FacebookAppId","FacebookSecret"),("FacebookWebAppId","FacebookWebAppSecret")})
        { var id = Get(idKey); var secret = Get(secretKey);
          if (id != null && secret != null) yield return (id.Trim(), secret); }
    }
    public bool HasSql => DefaultConnection != null;
    public bool HasDynamics => MicrosoftDynamicsCRM != null;
    // Presence only, for health reporting. Never expose values.
    public object Presence() => new {
        apiKey = ApiKey != null, validateApiKey = ValidateApiKey,
        defaultConnection = HasSql, microsoftDynamicsCRM = HasDynamics,
        stripe = StripeAccount != null, stripeWebhook = StripeWebhookSecret != null,
        gemini = GeminiApiKey != null, twilio = TwilioAuthToken != null };
}
