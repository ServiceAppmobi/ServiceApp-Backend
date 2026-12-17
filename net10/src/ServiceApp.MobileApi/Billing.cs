using System.Text.Json;
namespace ServiceApp.MobileApi;

// Stage 4C/5A: Receptionist tenant provisioning + billing, ported from legacy
// ReceptionistController (main) with identical routes, JSON formats, error
// bodies and gate/idempotency rules. Stripe calls go through IStripeClient
// (REST). Mutating operations are serialised in-process so a double-tap /
// webhook replay cannot create a second customer/subscription or reset
// minutes twice; cross-instance safety still relies on the legacy
// PaidUntilUtc period checks (no schema change).
public record BillingResult(int Status, object? Body);
public record TenantAuthContext(IReadOnlyList<string> AuthenticatedIds,
    string? TenantApiKey, bool HasAuthorizationHeader, bool AppApiKeyValid)
{
    public static readonly TenantAuthContext Anonymous =
        new(Array.Empty<string>(), null, false, false);
}

public class BillingService
{
    private readonly PlanCatalog _catalog;
    private readonly ITenantRepository _tenants;
    private readonly IStripeClient _stripe;
    private readonly LegacyConfig _cfg;
    private readonly Func<DateTime> _utcNow;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BillingService(PlanCatalog catalog, ITenantRepository tenants,
        IStripeClient stripe, LegacyConfig cfg, Func<DateTime>? utcNow = null)
    {
        _catalog = catalog; _tenants = tenants; _stripe = stripe; _cfg = cfg;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    // ---- Legacy helpers ----
    public bool HasPaidSubscription(ReceptionistTenant? tenant)
    {
        if (tenant == null || string.IsNullOrWhiteSpace(tenant.PlanId)) return false;
        if (string.Equals(tenant.PlanId, "free", StringComparison.OrdinalIgnoreCase)) return false;
        if (tenant.PaymentFailed) return false;
        if (tenant.SubscriptionStatus == "canceled" || tenant.SubscriptionStatus == "unpaid"
            || tenant.SubscriptionStatus == "incomplete_expired") return false;
        // Legacy paid tenants have no PaidUntilUtc yet; new payments set it (+1 month).
        if (tenant.PaidUntilUtc.HasValue && tenant.PaidUntilUtc.Value <= _utcNow()) return false;
        return tenant.MinutesUsed < tenant.MinutesLimit;
    }
    public static BillingResult PaymentRequired(ReceptionistTenant tenant) => new(402, new
    {
        error = "payment_required",
        message = "A paid AI Receptionist subscription is required to enable Auto or Auto Calendar mode.",
        plan = tenant.PlanId ?? "free"
    });
    private static BillingResult JsonError(int status, string error, string message,
        string? action = null) => new(status, new { error, message, action });
    private static BillingResult TenantUnauthorized() => JsonError(401, "tenant_unauthorized",
        "Please sign in again to access your Receptionist account.", "sign_in");
    private static BillingResult Unavailable() => JsonError(503, "receptionist_unavailable",
        "Receptionist is temporarily unavailable. Please retry.", "retry");
    private static BillingResult BadRequestMessage(string message) =>
        new(400, new { message });

    private static bool LooksLikeEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var v = value.Trim();
        var at = v.IndexOf('@');
        return at > 0 && at < v.Length - 1 && v.IndexOf('.', at) > at + 1
            && v.IndexOf(' ') < 0;
    }
    private bool HasValidTenantKey(ReceptionistTenant? tenant, TenantAuthContext auth) =>
        tenant != null && !string.IsNullOrWhiteSpace(auth.TenantApiKey)
        && TenantFactory.FixedTimeEquals(auth.TenantApiKey.Trim(), tenant.ApiKey);
    private static bool BearerMatchesTenantOwner(ReceptionistTenant? tenant,
        IReadOnlyList<string> authenticatedIds) =>
        tenant != null && !string.IsNullOrWhiteSpace(tenant.OwnerUserId)
        && authenticatedIds.Any(id => string.Equals(id, tenant.OwnerUserId.Trim(),
            StringComparison.OrdinalIgnoreCase));

    // Per-tenant x-api-key OR login Bearer matching the tenant owner. The
    // shared app Api-Key alone never grants access to an arbitrary tenant.
    public ReceptionistTenant? AuthorizeTenant(string tenantId, TenantAuthContext auth)
    {
        var tenant = _tenants.GetTenant(tenantId);
        if (tenant == null) return null;
        return HasValidTenantKey(tenant, auth)
            || BearerMatchesTenantOwner(tenant, auth.AuthenticatedIds) ? tenant : null;
    }

    public ReceptionistTenantInfoDto BuildTenantInfo(ReceptionistTenant t, bool includeApiKey)
    {
        var number = string.IsNullOrWhiteSpace(t.TwilioNumber)
            ? _cfg.DefaultTwilioNumber : t.TwilioNumber;
        return new ReceptionistTenantInfoDto
        {
            Id = t.TenantId,
            ApiKey = includeApiKey ? t.ApiKey : null,
            Config = t.Config ?? ReceptionistConfig.CreateDefault(),
            Phones = new List<ReceptionistPhoneDto>
            {
                new()
                {
                    Id = "phone-primary",
                    PhoneNumber = number,
                    Country = number.StartsWith("+55") ? "BR"
                        : number.StartsWith("+48") ? "PL" : "US",
                    Status = "active"
                }
            }
        };
    }

    // ---- Provision (POST /api/tenants/provision) ----
    public async Task<BillingResult> ProvisionAsync(ReceptionistProvisionRequest? req,
        TenantAuthContext auth)
    {
        await _gate.WaitAsync();
        try { return await ProvisionLockedAsync(req, auth); }
        catch (Exception) { return JsonError(503, "receptionist_unavailable",
            "Receptionist is temporarily unavailable. Please retry in a moment.", "retry"); }
        finally { _gate.Release(); }
    }

    private async Task<BillingResult> ProvisionLockedAsync(
        ReceptionistProvisionRequest? req, TenantAuthContext auth)
    {
        var authenticatedIds = auth.AuthenticatedIds;
        var hasBearer = authenticatedIds.Count > 0;
        var canonicalOwner = hasBearer ? authenticatedIds[0] : null;
        var bodyOwnerId = req != null && !string.IsNullOrWhiteSpace(req.UserId)
            ? req.UserId.Trim() : null;
        // req.Email is never ownership proof (unauthenticated body value).
        var linkage = hasBearer ? _tenants.GetAccountLinkage(authenticatedIds) : null;
        var ownerIds = linkage != null ? linkage.OwnerIds : authenticatedIds.ToList();
        var authenticatedEmails = ownerIds.Where(LooksLikeEmail)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (linkage != null && LooksLikeEmail(linkage.Email)
            && !authenticatedEmails.Contains(linkage.Email!.Trim(),
                StringComparer.OrdinalIgnoreCase))
            authenticatedEmails.Add(linkage.Email.Trim());

        ReceptionistTenant? existing = null;
        foreach (var id in ownerIds)
        {
            existing = _tenants.GetTenantByOwner(id);
            if (existing != null) break;
        }
        ReceptionistTenant? bodyTenant = null;
        if (bodyOwnerId != null
            && !ownerIds.Contains(bodyOwnerId, StringComparer.OrdinalIgnoreCase))
            bodyTenant = _tenants.GetTenantByOwner(bodyOwnerId);

        if (existing != null)
        {
            if (hasBearer && bodyTenant != null
                && !string.Equals(bodyTenant.TenantId, existing.TenantId,
                    StringComparison.OrdinalIgnoreCase)
                && HasPaidSubscription(bodyTenant) && !HasPaidSubscription(existing))
            {
                var (canRelink, _) = await CanRelinkTenantToLoginAsync(
                    bodyTenant, linkage, authenticatedEmails);
                if (canRelink)
                    return Ok(BuildTenantInfo(ApplyProvisionCountry(bodyTenant, req), true));
            }
            RelinkTenantOwner(existing, canonicalOwner);
            return Ok(BuildTenantInfo(ApplyProvisionCountry(existing, req), true));
        }

        if (bodyTenant != null)
        {
            if (HasValidTenantKey(bodyTenant, auth))
            {
                RelinkTenantOwner(bodyTenant, canonicalOwner);
                return Ok(BuildTenantInfo(ApplyProvisionCountry(bodyTenant, req), true));
            }
            if (!hasBearer)
            {
                return JsonError(401, "tenant_recovery_requires_login",
                    auth.HasAuthorizationHeader
                        ? "Your sign-in has expired. Please sign in again, then reopen My Receptionist -- your account will be recovered automatically."
                        : "Please sign in, then reopen My Receptionist -- your existing account will be recovered automatically.",
                    "sign_in");
            }
            var (canRelink, stripeInconclusive) = await CanRelinkTenantToLoginAsync(
                bodyTenant, linkage, authenticatedEmails);
            if (canRelink)
            {
                RelinkTenantOwner(bodyTenant, canonicalOwner);
                return Ok(BuildTenantInfo(ApplyProvisionCountry(bodyTenant, req), true));
            }
            if (stripeInconclusive)
            {
                return JsonError(503, "receptionist_unavailable",
                    "We could not verify your existing subscription just now. Please retry in a moment -- your account and subscription are safe.",
                    "retry");
            }
            // Fall through: create a fresh tenant for the login, old untouched.
        }
        else if (hasBearer)
        {
            var relinkable = await FindRelinkableTenantForLoginAsync(linkage, authenticatedEmails);
            if (relinkable != null)
            {
                RelinkTenantOwner(relinkable, canonicalOwner);
                return Ok(BuildTenantInfo(ApplyProvisionCountry(relinkable, req), true));
            }
        }

        if (!hasBearer && !auth.AppApiKeyValid)
        {
            return JsonError(401, "unauthorized",
                "Please sign in to set up your Receptionist account.", "sign_in");
        }
        var ownerId = hasBearer ? canonicalOwner : bodyOwnerId;
        var tenant = _tenants.ProvisionOrGetByOwner(ownerId,
            req?.BusinessName, req?.OwnerName, req?.Phone, req?.Language);
        return Ok(BuildTenantInfo(ApplyProvisionCountry(tenant, req), true));
    }

    private static BillingResult Ok(object body) => new(200, body);

    private ReceptionistTenant ApplyProvisionCountry(ReceptionistTenant tenant,
        ReceptionistProvisionRequest? req)
    {
        var provisionCountry = PlanCatalog.NormalizeCountry(req?.Country);
        if (provisionCountry != null)
        {
            tenant.Country = provisionCountry;
            tenant.Region = PlanCatalog.RegionForCountry(provisionCountry);
            _tenants.SaveTenant(tenant);
        }
        return tenant;
    }
    private void RelinkTenantOwner(ReceptionistTenant tenant, string? canonicalOwner)
    {
        if (!string.IsNullOrWhiteSpace(canonicalOwner)
            && !string.Equals(tenant.OwnerUserId, canonicalOwner,
                StringComparison.OrdinalIgnoreCase))
        {
            tenant.OwnerUserId = canonicalOwner;
            _tenants.SaveTenant(tenant);
        }
    }

    private async Task<(bool CanRelink, bool StripeInconclusive)>
        CanRelinkTenantToLoginAsync(ReceptionistTenant tenant,
            ReceptionistAccountLinkage? linkage, List<string> authenticatedEmails)
    {
        if (linkage != null)
        {
            if (!string.IsNullOrWhiteSpace(linkage.StripeCustomerId)
                && string.Equals(linkage.StripeCustomerId.Trim(), tenant.StripeCustomerId,
                    StringComparison.Ordinal)) return (true, false);
            if (!string.IsNullOrWhiteSpace(linkage.StripeSubscriptionId)
                && string.Equals(linkage.StripeSubscriptionId.Trim(),
                    tenant.StripeSubscriptionId, StringComparison.Ordinal)) return (true, false);
        }
        var hasStripeIds = !string.IsNullOrWhiteSpace(tenant.StripeCustomerId)
            || (!string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
                && tenant.StripeSubscriptionId.StartsWith("sub_", StringComparison.Ordinal));
        if (!hasStripeIds || authenticatedEmails.Count == 0) return (false, false);
        if (LooksLikeEmail(tenant.OwnerUserId)
            && !authenticatedEmails.Contains(tenant.OwnerUserId!.Trim(),
                StringComparer.OrdinalIgnoreCase)) return (false, false);
        if (!_stripe.IsConfigured) return (false, false);
        try
        {
            var customerId = tenant.StripeCustomerId;
            if (string.IsNullOrWhiteSpace(customerId)
                && tenant.StripeSubscriptionId!.StartsWith("sub_", StringComparison.Ordinal))
            {
                var sub = await _stripe.GetSubscriptionAsync(tenant.StripeSubscriptionId.Trim());
                customerId = sub.CustomerId;
            }
            if (string.IsNullOrWhiteSpace(customerId)) return (false, false);
            var customer = await _stripe.GetCustomerAsync(customerId.Trim());
            if (customer.Deleted || string.IsNullOrWhiteSpace(customer.Email))
                return (false, false);
            return (authenticatedEmails.Contains(customer.Email.Trim(),
                StringComparer.OrdinalIgnoreCase), false);
        }
        catch (StripeApiException ex)
        {
            // 429/5xx transient; 404/401/403 conclusive (legacy rule).
            return (false, ex.StatusCode == 429 || ex.StatusCode >= 500);
        }
        catch (Exception) { return (false, true); }
    }

    private async Task<ReceptionistTenant?> FindRelinkableTenantForLoginAsync(
        ReceptionistAccountLinkage? linkage, List<string> authenticatedEmails)
    {
        try
        {
            if (linkage != null)
            {
                var byCustomer = _tenants.FindTenantByStripeCustomerId(linkage.StripeCustomerId);
                if (byCustomer != null) return byCustomer;
                var bySubscription =
                    _tenants.FindTenantByStripeSubscriptionId(linkage.StripeSubscriptionId);
                if (bySubscription != null) return bySubscription;
            }
            if (authenticatedEmails.Count == 0 || !_stripe.IsConfigured) return null;
            foreach (var email in authenticatedEmails)
            {
                foreach (var customer in await _stripe.ListCustomersByEmailAsync(email, 10))
                {
                    var tenant = _tenants.FindTenantByStripeCustomerId(customer.Id);
                    if (tenant == null) continue;
                    if (LooksLikeEmail(tenant.OwnerUserId)
                        && !authenticatedEmails.Contains(tenant.OwnerUserId!.Trim(),
                            StringComparer.OrdinalIgnoreCase)) continue;
                    return tenant;
                }
            }
        }
        catch (Exception) { /* best-effort discovery; caller creates fresh tenant */ }
        return null;
    }

    // ---- Tenant info / config (402 gate surface) ----
    public BillingResult GetTenant(string tenantId, TenantAuthContext auth)
    {
        try
        {
            var tenant = AuthorizeTenant(tenantId, auth);
            return tenant == null ? TenantUnauthorized()
                : Ok(BuildTenantInfo(tenant, false));
        }
        catch (Exception) { return Unavailable(); }
    }

    public async Task<BillingResult> SaveConfigAsync(string tenantId,
        ReceptionistConfig? config, TenantAuthContext auth)
    {
        await _gate.WaitAsync();
        try
        {
            ReceptionistTenant? tenant;
            try { tenant = AuthorizeTenant(tenantId, auth); }
            catch (Exception) { return Unavailable(); }
            if (tenant == null) return TenantUnauthorized();
            if (config == null) return BadRequestMessage("Missing config body.");
            if (string.IsNullOrWhiteSpace(config.VoiceName))
                config.VoiceName = tenant.Config != null
                    && !string.IsNullOrWhiteSpace(tenant.Config.VoiceName)
                    ? tenant.Config.VoiceName : "Aoede";
            if (string.IsNullOrWhiteSpace(config.VoiceLanguage))
                config.VoiceLanguage = tenant.Config != null
                    && !string.IsNullOrWhiteSpace(tenant.Config.VoiceLanguage)
                    ? tenant.Config.VoiceLanguage : "pt-BR";
            if (string.IsNullOrWhiteSpace(config.Mode))
                config.Mode = tenant.Config != null
                    && !string.IsNullOrWhiteSpace(tenant.Config.Mode)
                    ? tenant.Config.Mode : "manual";
            config.Mode = config.Mode.Trim().ToLowerInvariant();
            if (config.Mode != "manual" && config.Mode != "auto" && config.Mode != "calendar")
                return BadRequestMessage("Invalid mode.");
            // Paid gate: Auto / Auto Calendar require a paid subscription.
            if (config.Mode != "manual" && !HasPaidSubscription(tenant))
                return PaymentRequired(tenant);
            tenant.Config = config;
            _tenants.SaveTenant(tenant);
            return Ok(new { saved = true, config = tenant.Config });
        }
        finally { _gate.Release(); }
    }

    // ---- Usage ----
    public BillingResult GetUsage(string tenantId, TenantAuthContext auth)
    {
        try
        {
            var tenant = AuthorizeTenant(tenantId, auth);
            if (tenant == null) return TenantUnauthorized();
            var left = Math.Max(0, tenant.MinutesLimit - tenant.MinutesUsed);
            var isPaid = HasPaidSubscription(tenant);
            return Ok(new ReceptionistUsageDto
            {
                Allowed = isPaid,
                Reason = isPaid ? null : tenant.PaymentFailed ? "payment_failed"
                    : left <= 0 && !string.Equals(tenant.PlanId, "free",
                        StringComparison.OrdinalIgnoreCase)
                        ? "minutes_exhausted" : "payment_required",
                Plan = tenant.PlanId ?? "free",
                MinutesUsed = tenant.MinutesUsed,
                MinutesLeft = left,
                Upgraded = isPaid,
                PaymentFailed = tenant.PaymentFailed,
                SubscriptionStatus = tenant.SubscriptionStatus,
                PaidUntilUtc = tenant.PaidUntilUtc,
                CancelAtPeriodEnd = tenant.CancelAtPeriodEnd,
                Country = tenant.Country,
                Region = tenant.Region ?? PlanCatalog.RegionForCountry(tenant.Country)
            });
        }
        catch (Exception) { return Unavailable(); }
    }

    // ---- Billing helpers ----
    private static string ResolveCountry(ReceptionistTenant tenant, string? requested) =>
        PlanCatalog.NormalizeCountry(requested)
        ?? PlanCatalog.NormalizeCountry(tenant.Country) ?? "BR";
    private static Dictionary<string, string> BillingMetadata(ReceptionistTenant tenant,
        ReceptionistPlanDto plan, string country) => new()
    {
        ["tenant_id"] = tenant.TenantId,
        ["plan_id"] = plan.Id,
        ["tier"] = plan.Tier ?? plan.Id,
        ["region"] = plan.Region ?? PlanCatalog.RegionForCountry(country),
        ["country"] = PlanCatalog.NormalizeCountry(country) ?? plan.Country ?? "BR",
        ["product"] = "ai_receptionist"
    };

    private async Task<string> EnsureStripeCustomerAsync(ReceptionistTenant tenant, string? email)
    {
        var previousCustomerId = tenant.StripeCustomerId;
        if (!string.IsNullOrWhiteSpace(tenant.StripeCustomerId))
        {
            try
            {
                var existing = await _stripe.GetCustomerAsync(tenant.StripeCustomerId);
                if (!existing.Deleted) return tenant.StripeCustomerId;
            }
            catch { /* stale/deleted customer: fall through and recreate */ }
            tenant.StripeCustomerId = null;
        }
        var customer = await _stripe.CreateCustomerAsync(email, tenant.TenantId,
            $"receptionist-customer-{tenant.TenantId}-{previousCustomerId ?? "new"}");
        tenant.StripeCustomerId = customer.Id;
        _tenants.SaveTenant(tenant);
        return customer.Id;
    }

    private async Task<StripeSubscription?> GetLiveSubscriptionAsync(ReceptionistTenant tenant)
    {
        if (string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
            || !tenant.StripeSubscriptionId.StartsWith("sub_", StringComparison.Ordinal))
            return null;
        StripeSubscription? subscription;
        try { subscription = await _stripe.GetSubscriptionAsync(tenant.StripeSubscriptionId); }
        catch { return null; }
        return subscription.Status == "canceled"
            || subscription.Status == "incomplete_expired" ? null : subscription;
    }

    // ---- Subscribe-native (iOS PaymentSheet) ----
    public async Task<BillingResult> SubscribeNativeAsync(string tenantId,
        ReceptionistCheckoutRequest? req, TenantAuthContext auth)
    {
        await _gate.WaitAsync();
        try
        {
            ReceptionistTenant? tenant;
            try { tenant = AuthorizeTenant(tenantId, auth); }
            catch (Exception) { return Unavailable(); }
            if (tenant == null) return TenantUnauthorized();
            var country = ResolveCountry(tenant, req?.Country);
            var plan = _catalog.FindPlan(req?.Plan, country);
            if (plan == null) return BadRequestMessage("Invalid plan.");
            try
            {
                var customerId = await EnsureStripeCustomerAsync(tenant, req?.Email);
                tenant.Country = country;
                tenant.Region = plan.Region;
                var ekSecret = await _stripe.CreateEphemeralKeyAsync(customerId);

                var subscription = await GetLiveSubscriptionAsync(tenant);
                if (subscription == null)
                {
                    subscription = await _stripe.CreateSubscriptionAsync(customerId,
                        plan.StripePriceId, BillingMetadata(tenant, plan, country),
                        $"receptionist-sub-{tenant.TenantId}-{plan.StripePriceId}-" +
                        $"{tenant.StripeSubscriptionId ?? "none"}");
                }
                else if (!string.Equals(tenant.StripePriceId, plan.StripePriceId,
                    StringComparison.Ordinal))
                {
                    subscription = await _stripe.UpdateSubscriptionAsync(subscription.Id,
                        subscription.ItemId, plan.StripePriceId, cancelAtPeriodEnd: false,
                        BillingMetadata(tenant, plan, country), expandPaymentIntent: true);
                }
                else
                {
                    if (subscription.CancelAtPeriodEnd)
                        subscription = await _stripe.UpdateSubscriptionAsync(subscription.Id,
                            null, null, cancelAtPeriodEnd: false, null);
                    subscription = await _stripe.GetSubscriptionAsync(subscription.Id,
                        expandPaymentIntent: true);
                }

                tenant.StripeSubscriptionId = subscription.Id;
                tenant.StripePriceId = plan.StripePriceId;
                tenant.SubscriptionStatus = subscription.Status;
                tenant.CancelAtPeriodEnd = subscription.CancelAtPeriodEnd;
                _tenants.SaveTenant(tenant);

                return Ok(new
                {
                    customerId,
                    ephemeralKeySecret = ekSecret,
                    paymentIntentClientSecret = subscription.PaymentIntentClientSecret,
                    subscriptionId = subscription.Id,
                    status = subscription.Status,
                    plan = plan.Id,
                    region = plan.Region,
                    country,
                    currency = plan.Currency,
                    amount = plan.Amount,
                    minutes = plan.Minutes
                });
            }
            catch (Exception ex) { return new BillingResult(502, new { error = ex.Message }); }
        }
        finally { _gate.Release(); }
    }

    // ---- Hosted Checkout (Android) ----
    public async Task<BillingResult> CreateCheckoutAsync(string tenantId,
        ReceptionistCheckoutRequest? req, TenantAuthContext auth)
    {
        await _gate.WaitAsync();
        try
        {
            ReceptionistTenant? tenant;
            try { tenant = AuthorizeTenant(tenantId, auth); }
            catch (Exception) { return Unavailable(); }
            if (tenant == null) return TenantUnauthorized();
            var country = ResolveCountry(tenant, req?.Country);
            var plan = _catalog.FindPlan(req?.Plan, country);
            if (plan == null) return BadRequestMessage("Invalid plan.");
            try
            {
                var customerId = await EnsureStripeCustomerAsync(tenant, req?.Email);
                tenant.Country = country;
                tenant.Region = plan.Region;

                // Never a second subscription via Checkout: change price in place.
                var existing = await GetLiveSubscriptionAsync(tenant);
                if (existing != null)
                {
                    if (!string.Equals(tenant.StripePriceId, plan.StripePriceId,
                            StringComparison.Ordinal) || existing.CancelAtPeriodEnd)
                    {
                        existing = await _stripe.UpdateSubscriptionAsync(existing.Id,
                            existing.ItemId, plan.StripePriceId, cancelAtPeriodEnd: false,
                            BillingMetadata(tenant, plan, country));
                    }
                    tenant.StripePriceId = plan.StripePriceId;
                    tenant.SubscriptionStatus = existing.Status;
                    tenant.CancelAtPeriodEnd = existing.CancelAtPeriodEnd;
                    _tenants.SaveTenant(tenant);
                    return Ok(new
                    {
                        url = (string?)null,
                        updated = true,
                        subscriptionId = existing.Id,
                        status = existing.Status,
                        plan = plan.Id,
                        region = plan.Region
                    });
                }
                _tenants.SaveTenant(tenant);
                var session = await _stripe.CreateCheckoutSessionAsync(customerId,
                    plan.StripePriceId, BillingMetadata(tenant, plan, country),
                    $"receptionist-checkout-{tenant.TenantId}-{plan.StripePriceId}-" +
                    $"{_utcNow():yyyyMMdd}");
                var checkoutUrl = session.Url
                    ?? "https://checkout.stripe.com/pay/" + session.Id;
                return Ok(new { url = checkoutUrl });
            }
            catch (Exception ex) { return new BillingResult(502, new { error = ex.Message }); }
        }
        finally { _gate.Release(); }
    }

    // ---- PIX (Brazil only, legacy CreatePix) ----
    // A PIX PaymentIntent cannot auto-renew: this pays for ONE month
    // manually. Card subscription is the auto-renewing route.
    public async Task<BillingResult> CreatePixAsync(string tenantId,
        ReceptionistPixRequest? req, TenantAuthContext auth)
    {
        await _gate.WaitAsync();
        try
        {
            ReceptionistTenant? tenant;
            try { tenant = AuthorizeTenant(tenantId, auth); }
            catch (Exception) { return Unavailable(); }
            if (tenant == null) return TenantUnauthorized();
            var plan = _catalog.FindPlan(req?.Plan, "BR");
            if (plan == null) return BadRequestMessage("Invalid plan.");
            try
            {
                var customerId = await EnsureStripeCustomerAsync(tenant, req?.PayerEmail);
                var metadata = BillingMetadata(tenant, plan, "BR");
                metadata["tax_id"] = req?.TaxId ?? "";
                var pi = await _stripe.CreatePixPaymentIntentAsync(customerId,
                    plan.AmountMinor, metadata,
                    !string.IsNullOrWhiteSpace(req?.PayerName)
                        ? req!.PayerName! : "ServiceApp User",
                    req?.PayerEmail);
                return Ok(new
                {
                    paymentIntentId = pi.Id,
                    status = pi.Status,
                    pixCode = pi.PixCode,
                    qrImageUrl = pi.QrImageUrl,
                    expiresAt = pi.ExpiresAt
                });
            }
            catch (Exception ex)
            {
                // Legacy CreatePix error body carries both fields.
                return new BillingResult(502,
                    new { error = ex.Message, message = ex.Message });
            }
        }
        finally { _gate.Release(); }
    }

    // ---- Verify payment (legacy VerifyPayment) ----
    public async Task<BillingResult> VerifyPaymentAsync(string tenantId,
        ReceptionistVerifyPaymentRequest? req, TenantAuthContext auth)
    {
        await _gate.WaitAsync();
        try
        {
            ReceptionistTenant? tenant;
            try { tenant = AuthorizeTenant(tenantId, auth); }
            catch (Exception) { return Unavailable(); }
            if (tenant == null) return TenantUnauthorized();
            var country = ResolveCountry(tenant, req?.Country);
            var plan = _catalog.FindPlan(req?.Plan, country);
            if (plan == null) return BadRequestMessage("Invalid plan.");
            var id = req?.SubscriptionId ?? req?.PaymentIntentId;
            if (string.IsNullOrWhiteSpace(id))
                return BadRequestMessage("Missing subscriptionId.");
            try
            {
                if (id.StartsWith("sub_", StringComparison.Ordinal))
                {
                    var sub = await _stripe.GetSubscriptionAsync(id);
                    sub.Metadata.TryGetValue("tenant_id", out var metaTenant);
                    var subPlan = _catalog.FindPlanByPriceId(sub.PriceId);
                    var periodEnd = sub.CurrentPeriodEnd.HasValue
                        ? DateTimeOffset.FromUnixTimeSeconds(sub.CurrentPeriodEnd.Value)
                            .UtcDateTime
                        : (DateTime?)null;
                    if (string.Equals(metaTenant, tenant.TenantId, StringComparison.Ordinal)
                        && subPlan != null && subPlan.Id == plan.Id
                        && (sub.Status == "active" || sub.Status == "trialing"))
                    {
                        tenant.StripeSubscriptionId = sub.Id;
                        tenant.SubscriptionStatus = sub.Status;
                        tenant.CancelAtPeriodEnd = sub.CancelAtPeriodEnd;
                        ActivatePlan(tenant, subPlan, periodEnd,
                            tenant.PaidUntilUtc == null
                            || (periodEnd.HasValue
                                && tenant.PaidUntilUtc.Value.AddMinutes(1) < periodEnd.Value),
                            country);
                        return Ok(new { status = "active", plan = plan.Id });
                    }
                    return Ok(new { status = sub.Status, plan = tenant.PlanId });
                }

                // Legacy one-off PaymentIntent (PIX / old builds).
                var pi = await _stripe.GetPaymentIntentAsync(id);
                pi.Metadata.TryGetValue("tenant_id", out var mTenant);
                pi.Metadata.TryGetValue("plan_id", out var mPlan);
                if (string.Equals(pi.Status, "succeeded", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(mTenant, tenant.TenantId, StringComparison.Ordinal)
                    && string.Equals(mPlan, plan.Id, StringComparison.OrdinalIgnoreCase)
                    && pi.Amount == plan.AmountMinor
                    && string.Equals(pi.Currency, plan.Currency,
                        StringComparison.OrdinalIgnoreCase))
                {
                    var already = string.Equals(tenant.StripeSubscriptionId, pi.Id,
                            StringComparison.Ordinal)
                        && tenant.PaidUntilUtc.HasValue
                        && tenant.PaidUntilUtc.Value > _utcNow();
                    tenant.StripeSubscriptionId = pi.Id;
                    ActivatePlan(tenant, plan,
                        already ? tenant.PaidUntilUtc : _utcNow().AddMonths(1),
                        !already, country);
                    return Ok(new { status = "active", plan = plan.Id });
                }
                return Ok(new { status = pi.Status, plan = tenant.PlanId });
            }
            catch (Exception ex)
            {
                return new BillingResult(502, new { error = ex.Message });
            }
        }
        finally { _gate.Release(); }
    }

    // ---- Cancel subscription (legacy CancelSubscription) ----
    public async Task<BillingResult> CancelSubscriptionAsync(string tenantId,
        TenantAuthContext auth)
    {
        await _gate.WaitAsync();
        try
        {
            ReceptionistTenant? tenant;
            try { tenant = AuthorizeTenant(tenantId, auth); }
            catch (Exception) { return Unavailable(); }
            if (tenant == null) return TenantUnauthorized();
            try
            {
                if (!string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
                    && tenant.StripeSubscriptionId.StartsWith("sub_",
                        StringComparison.Ordinal))
                {
                    // Cancel at period end: access continues until PaidUntilUtc.
                    var sub = await _stripe.UpdateSubscriptionAsync(
                        tenant.StripeSubscriptionId, null, null,
                        cancelAtPeriodEnd: true, null);
                    tenant.CancelAtPeriodEnd = true;
                    tenant.SubscriptionStatus = sub.Status;
                    _tenants.SaveTenant(tenant);
                    return Ok(new
                    {
                        cancelled = true,
                        cancelAtPeriodEnd = true,
                        paidUntilUtc = tenant.PaidUntilUtc
                    });
                }
            }
            catch (Exception ex)
            {
                return new BillingResult(502, new { error = ex.Message });
            }
            // Legacy one-off payment: nothing renews, end access now.
            tenant.PlanId = "free";
            tenant.MinutesLimit = 15;
            tenant.PaidUntilUtc = null;
            tenant.CurrentPeriodEndUtc = null;
            tenant.StripeSubscriptionId = null;
            tenant.SubscriptionStatus = "canceled";
            if (tenant.Config != null) tenant.Config.Mode = "manual";
            _tenants.SaveTenant(tenant);
            return Ok(new { cancelled = true, cancelAtPeriodEnd = false });
        }
        finally { _gate.Release(); }
    }

    // ---- Stripe webhook ----
    public async Task<BillingResult> StripeWebhookAsync(string payload, string? signature)
    {
        var secret = _cfg.StripeWebhookSecret;
        if (string.IsNullOrWhiteSpace(secret))
            return new BillingResult(503, new { error = "webhook_secret_not_configured" });
        if (!StripeWebhookSignature.Verify(payload, signature, secret))
            return BadRequestMessage("Webhook signature verification failed.");
        await _gate.WaitAsync();
        try
        {
            JsonElement root;
            try { root = JsonDocument.Parse(payload).RootElement; }
            catch { return BadRequestMessage("Invalid webhook payload."); }
            var type = Str(root, "type");
            if (!root.TryGetProperty("data", out var data)
                || !data.TryGetProperty("object", out var obj)
                || obj.ValueKind != JsonValueKind.Object)
                return new BillingResult(200, null);
            if (type == "invoice.paid" || type == "invoice.payment_failed")
                HandleInvoiceEvent(type, obj);
            else if (type == "customer.subscription.updated"
                || type == "customer.subscription.deleted")
                HandleSubscriptionEvent(type, obj);
            else if (type == "payment_intent.succeeded"
                || type == "payment_intent.payment_failed")
                HandlePaymentIntentEvent(type, obj);
            return new BillingResult(200, null);
        }
        finally { _gate.Release(); }
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static long? Long(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;
    private static DateTime? UnixToUtc(JsonElement? token)
    {
        if (token == null || token.Value.ValueKind != JsonValueKind.Number
            || !token.Value.TryGetInt64(out var secs) || secs <= 0) return null;
        return DateTimeOffset.FromUnixTimeSeconds(secs).UtcDateTime;
    }
    private static JsonElement? Prop(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : null;

    private void ActivatePlan(ReceptionistTenant tenant, ReceptionistPlanDto plan,
        DateTime? periodEndUtc, bool resetMinutes, string? country = null)
    {
        tenant.PlanId = plan.Id;
        tenant.MinutesLimit = plan.Minutes;
        if (resetMinutes) tenant.MinutesUsed = 0;
        tenant.PaymentFailed = false;
        var c = PlanCatalog.NormalizeCountry(country)
            ?? PlanCatalog.NormalizeCountry(plan.Country);
        if (c != null) tenant.Country = c;
        tenant.Region = plan.Region;
        tenant.StripePriceId = plan.StripePriceId;
        if (periodEndUtc.HasValue)
        {
            tenant.PaidUntilUtc = periodEndUtc.Value;
            tenant.CurrentPeriodEndUtc = periodEndUtc.Value;
        }
        _tenants.SaveTenant(tenant);
    }

    private ReceptionistTenant? TenantFromStripeObject(JsonElement obj)
    {
        var meta = Prop(obj, "metadata");
        var tenantId = meta != null ? Str(meta.Value, "tenant_id") : null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            var byMeta = _tenants.GetTenant(tenantId);
            if (byMeta != null) return byMeta;
        }
        var subId = Str(obj, "subscription")
            ?? (Str(obj, "object") == "subscription" ? Str(obj, "id") : null);
        var bySub = _tenants.FindTenantByStripeSubscriptionId(subId);
        if (bySub != null) return bySub;
        return _tenants.FindTenantByStripeCustomerId(Str(obj, "customer"));
    }

    private ReceptionistPlanDto? PlanFromInvoice(JsonElement invoice)
    {
        var lines = Prop(invoice, "lines");
        var data = lines != null ? Prop(lines.Value, "data") : null;
        if (data != null && data.Value.ValueKind == JsonValueKind.Array)
            foreach (var line in data.Value.EnumerateArray())
            {
                var price = Prop(line, "price");
                var pricing = Prop(line, "pricing");
                var priceDetails = pricing != null ? Prop(pricing.Value, "price_details") : null;
                var priceId = (price != null ? Str(price.Value, "id") : null)
                    ?? (priceDetails != null ? Str(priceDetails.Value, "price") : null);
                var plan = _catalog.FindPlanByPriceId(priceId);
                if (plan != null) return plan;
            }
        return null;
    }

    private void HandleInvoiceEvent(string type, JsonElement invoice)
    {
        var tenant = TenantFromStripeObject(invoice);
        var plan = PlanFromInvoice(invoice);
        if (tenant == null || plan == null) return;
        if (!string.Equals(Str(invoice, "currency"), plan.Currency,
            StringComparison.OrdinalIgnoreCase)) return;
        if (type == "invoice.paid")
        {
            // Prorated plan changes legitimately pay less than full price.
            var amountPaid = Long(invoice, "amount_paid") ?? 0;
            if (amountPaid < 0) return;
            DateTime? periodEnd = null;
            var lines = Prop(invoice, "lines");
            var data = lines != null ? Prop(lines.Value, "data") : null;
            if (data != null && data.Value.ValueKind == JsonValueKind.Array
                && data.Value.GetArrayLength() > 0)
            {
                var period = Prop(data.Value[0], "period");
                periodEnd = UnixToUtc(period != null ? Prop(period.Value, "end") : null);
            }
            periodEnd ??= _utcNow().AddMonths(1);
            // Idempotent: replaying the same invoice must not reset minutes again.
            var isNewPeriod = !tenant.PaidUntilUtc.HasValue
                || periodEnd.Value > tenant.PaidUntilUtc.Value.AddMinutes(1);
            tenant.StripeSubscriptionId = Str(invoice, "subscription")
                ?? tenant.StripeSubscriptionId;
            tenant.SubscriptionStatus = "active";
            var meta = Prop(invoice, "metadata");
            ActivatePlan(tenant, plan, periodEnd, isNewPeriod,
                meta != null ? Str(meta.Value, "country") : tenant.Country);
        }
        else
        {
            tenant.SubscriptionStatus = "past_due";
            if (!tenant.PaidUntilUtc.HasValue || tenant.PaidUntilUtc.Value <= _utcNow())
            {
                tenant.PaymentFailed = true;
                if (tenant.Config != null) tenant.Config.Mode = "manual";
            }
            _tenants.SaveTenant(tenant);
        }
    }

    private void HandleSubscriptionEvent(string type, JsonElement sub)
    {
        var tenant = TenantFromStripeObject(sub);
        if (tenant == null) return;
        string? priceId = null;
        var items = Prop(sub, "items");
        var data = items != null ? Prop(items.Value, "data") : null;
        if (data != null && data.Value.ValueKind == JsonValueKind.Array
            && data.Value.GetArrayLength() > 0)
        {
            var price = Prop(data.Value[0], "price");
            priceId = price != null ? Str(price.Value, "id") : null;
        }
        var plan = _catalog.FindPlanByPriceId(priceId);
        var status = Str(sub, "status");
        var periodEnd = UnixToUtc(Prop(sub, "current_period_end"));
        tenant.StripeSubscriptionId = Str(sub, "id") ?? tenant.StripeSubscriptionId;
        tenant.SubscriptionStatus = status;
        tenant.CancelAtPeriodEnd = Prop(sub, "cancel_at_period_end")?.ValueKind
            == JsonValueKind.True;

        if (type == "customer.subscription.deleted" || status == "canceled"
            || status == "incomplete_expired" || status == "unpaid")
        {
            tenant.PlanId = "free";
            tenant.MinutesLimit = 15;
            tenant.PaidUntilUtc = null;
            tenant.CurrentPeriodEndUtc = null;
            tenant.PaymentFailed = status == "unpaid";
            if (tenant.Config != null) tenant.Config.Mode = "manual";
            _tenants.SaveTenant(tenant);
            return;
        }
        if (plan != null && (status == "active" || status == "trialing"))
        {
            var isNewPeriod = periodEnd.HasValue
                && (!tenant.PaidUntilUtc.HasValue
                    || periodEnd.Value > tenant.PaidUntilUtc.Value.AddMinutes(1));
            var meta = Prop(sub, "metadata");
            ActivatePlan(tenant, plan, periodEnd, isNewPeriod,
                meta != null ? Str(meta.Value, "country") : tenant.Country);
            return;
        }
        if (status == "past_due"
            && (!tenant.PaidUntilUtc.HasValue || tenant.PaidUntilUtc.Value <= _utcNow()))
        {
            tenant.PaymentFailed = true;
            if (tenant.Config != null) tenant.Config.Mode = "manual";
        }
        _tenants.SaveTenant(tenant);
    }

    private void HandlePaymentIntentEvent(string type, JsonElement pi)
    {
        // PIX / pre-subscription builds: one month, no renewal. Subscription
        // invoice PaymentIntents have no tenant metadata and are ignored here.
        var meta = Prop(pi, "metadata");
        if (meta == null || Str(meta.Value, "tenant_id") == null
            || Str(meta.Value, "plan_id") == null) return;
        var tenant = _tenants.GetTenant(Str(meta.Value, "tenant_id"));
        var country = Str(meta.Value, "country") ?? "BR";
        var plan = _catalog.FindPlan(Str(meta.Value, "plan_id"), country);
        if (tenant == null || plan == null) return;
        if ((Long(pi, "amount") ?? 0) != plan.AmountMinor) return;
        if (!string.Equals(Str(pi, "currency"), plan.Currency,
            StringComparison.OrdinalIgnoreCase)) return;
        if (type == "payment_intent.succeeded")
        {
            var already = string.Equals(tenant.StripeSubscriptionId, Str(pi, "id"),
                    StringComparison.Ordinal)
                && tenant.PaidUntilUtc.HasValue && tenant.PaidUntilUtc.Value > _utcNow();
            if (already) return;
            tenant.StripeSubscriptionId = Str(pi, "id");
            ActivatePlan(tenant, plan, _utcNow().AddMonths(1), true, country);
        }
        else
        {
            tenant.PaymentFailed = true;
            if (tenant.Config != null) tenant.Config.Mode = "manual";
            _tenants.SaveTenant(tenant);
        }
    }
}
