using System.Text.Json.Serialization;
namespace ServiceApp.MobileApi;

// Legacy ReceptionistModels.cs DTOs, field names/order/defaults unchanged.
public class ReceptionistConfig
{
    [JsonPropertyName("business_name")] public string? BusinessName { get; set; }
    [JsonPropertyName("receptionist_name")] public string? ReceptionistName { get; set; }
    [JsonPropertyName("greeting_style")] public string? GreetingStyle { get; set; }
    [JsonPropertyName("greeting_text")] public string? GreetingText { get; set; }
    [JsonPropertyName("owner_name")] public string? OwnerName { get; set; }
    [JsonPropertyName("services_text")] public string? ServicesText { get; set; }
    [JsonPropertyName("pricing_text")] public string? PricingText { get; set; }
    [JsonPropertyName("hours_text")] public string? HoursText { get; set; }
    [JsonPropertyName("facts_text")] public string? FactsText { get; set; }
    [JsonPropertyName("transfer_number")] public string? TransferNumber { get; set; }
    [JsonPropertyName("booking_enabled")] public bool BookingEnabled { get; set; }
    [JsonPropertyName("voice_name")] public string? VoiceName { get; set; }
    [JsonPropertyName("voice_language")] public string? VoiceLanguage { get; set; }
    [JsonPropertyName("speaking_style")] public string? SpeakingStyle { get; set; }
    [JsonPropertyName("mode")] public string? Mode { get; set; }
    [JsonPropertyName("ring_delay_seconds")] public int RingDelaySeconds { get; set; }
    [JsonPropertyName("visit_duration_minutes")] public int VisitDurationMinutes { get; set; }
    [JsonPropertyName("accepted_languages")] public string? AcceptedLanguages { get; set; }
    [JsonPropertyName("sms_confirmation")] public bool SmsConfirmation { get; set; }
    [JsonPropertyName("whatsapp_summaries")] public bool WhatsappSummaries { get; set; }
    [JsonPropertyName("push_notifications")] public bool PushNotifications { get; set; }

    public static ReceptionistConfig CreateDefault() => new()
    {
        BusinessName = "ServiceApp",
        ReceptionistName = "Sofia",
        GreetingStyle = "company",
        // Empty = owner has not written a greeting; standard greeting,
        // naming no company or service (legacy rule, unchanged).
        GreetingText = "",
        OwnerName = "",
        ServicesText = "Consultation, Visit",
        PricingText = "Consultation: R$150; Visit: R$800",
        HoursText = "Mon-Fri 09:00-18:00",
        FactsText = "",
        TransferNumber = "",
        BookingEnabled = false,
        VoiceName = "Aoede",
        VoiceLanguage = "pt-BR",
        SpeakingStyle = "warm_natural",
        Mode = "manual",
        RingDelaySeconds = 15,
        VisitDurationMinutes = 60,
        AcceptedLanguages = "pt,es,en",
        SmsConfirmation = true,
        WhatsappSummaries = true,
        PushNotifications = true
    };
}

public class ReceptionistPhoneDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("phone_number")] public string? PhoneNumber { get; set; }
    [JsonPropertyName("country")] public string? Country { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
}

public class ReceptionistTenantInfoDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("api_key")] public string? ApiKey { get; set; }
    [JsonPropertyName("config")] public ReceptionistConfig? Config { get; set; }
    [JsonPropertyName("phones")] public List<ReceptionistPhoneDto>? Phones { get; set; }
}

public record ReceptionistProvisionRequest(string? UserId, string? Email, string? BusinessName,
    string? OwnerName, string? Phone, string? Language, string? Country);
public record ReceptionistCheckoutRequest(string? Plan, string? Country, string? Email);
// Legacy ReceptionistPixRequest {plan,payerName,payerEmail,taxId} and
// ReceptionistVerifyPaymentRequest {paymentIntentId,subscriptionId,plan,country}.
public record ReceptionistPixRequest(string? Plan, string? PayerName,
    string? PayerEmail, string? TaxId);
public record ReceptionistVerifyPaymentRequest(string? PaymentIntentId,
    string? SubscriptionId, string? Plan, string? Country);

public class ReceptionistPlanDto
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("price_brl")] public int PriceBrl { get; set; }
    [JsonPropertyName("minutes")] public int Minutes { get; set; }
    [JsonPropertyName("stripe_price_id")] public string StripePriceId { get; set; } = "";
    [JsonPropertyName("interval")] public string Interval { get; set; } = "month";
    [JsonPropertyName("country")] public string? Country { get; set; }
    [JsonPropertyName("region")] public string Region { get; set; } = "";
    [JsonPropertyName("tier")] public string Tier { get; set; } = "";
    [JsonPropertyName("currency")] public string Currency { get; set; } = "";
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("amount_minor")] public long AmountMinor { get; set; }
    [JsonPropertyName("priceId")] public string PriceId { get => StripePriceId; set => StripePriceId = value; }
    [JsonPropertyName("languages")] public List<string> Languages { get; set; } = new();
}

public class ReceptionistUsageDto
{
    [JsonPropertyName("allowed")] public bool Allowed { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("plan")] public string Plan { get; set; } = "free";
    [JsonPropertyName("minutes_used")] public int MinutesUsed { get; set; }
    [JsonPropertyName("minutes_left")] public int MinutesLeft { get; set; }
    [JsonPropertyName("upgraded")] public bool Upgraded { get; set; }
    [JsonPropertyName("payment_failed")] public bool PaymentFailed { get; set; }
    [JsonPropertyName("subscription_status")] public string? SubscriptionStatus { get; set; }
    [JsonPropertyName("paid_until_utc")] public DateTime? PaidUntilUtc { get; set; }
    [JsonPropertyName("cancel_at_period_end")] public bool CancelAtPeriodEnd { get; set; }
    [JsonPropertyName("country")] public string? Country { get; set; }
    [JsonPropertyName("region")] public string? Region { get; set; }
}

// dbo.ReceptionistTenants row (legacy ReceptionistTenantRecord).
public class ReceptionistTenant
{
    public string TenantId { get; set; } = "";
    public string? OwnerUserId { get; set; }
    public string ApiKey { get; set; } = "";
    public string? TwilioNumber { get; set; }
    public string PlanId { get; set; } = "free";
    public int MinutesUsed { get; set; }
    public int MinutesLimit { get; set; } = 15;
    public string? StripeCustomerId { get; set; }
    public string? StripeSubscriptionId { get; set; }
    public string? StripePriceId { get; set; }
    public string? Country { get; set; }
    public string? Region { get; set; }
    public string? SubscriptionStatus { get; set; }
    public DateTime? CurrentPeriodEndUtc { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public bool PaymentFailed { get; set; }
    public string? ApnsToken { get; set; }
    public string? FcmToken { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PaidUntilUtc { get; set; }
    public ReceptionistConfig Config { get; set; } = ReceptionistConfig.CreateDefault();
}

// Server-side identity linkage for an authenticated login (legacy
// ReceptionistStore.ReceptionistAccountLinkage).
public class ReceptionistAccountLinkage
{
    public List<string> OwnerIds { get; } = new();
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? StripeCustomerId { get; set; }
    public string? StripeSubscriptionId { get; set; }
    public void AddOwnerId(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && !OwnerIds.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase))
            OwnerIds.Add(value.Trim());
    }
}
