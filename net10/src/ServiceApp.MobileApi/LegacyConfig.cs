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
            if (!string.IsNullOrWhiteSpace(v) && v != "REPLACE_ON_SERVER") return v;
        }
        return null;
    }
    public string? ApiKey => Get("Api-Key");
    public bool ValidateApiKey => bool.TryParse(Get("ValidateApiKey"), out var b) ? b : true;
    // Legacy connection string names; CI/deploy env aliases map onto them.
    public string? DefaultConnection => Get("ConnectionStrings:DefaultConnection", "DefaultConnection", "SQL_CONNECTION_STRING");
    public string? MicrosoftDynamicsCRM => Get("ConnectionStrings:MicrosoftDynamicsCRM", "MicrosoftDynamicsCRM", "CRM_CONNECTION_STRING");
    public string? StripeAccount => Get("Stripe_Account", "Stripe_Secret_Key", "STRIPE_SECRET_KEY");
    public string? StripeWebhookSecret => Get("Stripe_Webhook_Secret", "STRIPE_WEBHOOK_SECRET");
    public bool HasSql => DefaultConnection != null;
    public bool HasDynamics => MicrosoftDynamicsCRM != null;
    // Presence only, for health reporting. Never expose values.
    public object Presence() => new {
        apiKey = ApiKey != null, validateApiKey = ValidateApiKey,
        defaultConnection = HasSql, microsoftDynamicsCRM = HasDynamics,
        stripe = StripeAccount != null, stripeWebhook = StripeWebhookSecret != null };
}
