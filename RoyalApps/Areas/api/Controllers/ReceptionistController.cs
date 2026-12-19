using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;
using Newtonsoft.Json.Linq;
using NLog;
using RoyalApps.Areas.api.Receptionist;
using Stripe;
using Stripe.Checkout;

namespace RoyalApps.Areas.api.Controllers
{
    /// <summary>
    /// Unified AI Receptionist REST & Twilio webhook controller hosted inside the existing
    /// ServiceApp Elastic Beanstalk IIS backend. Serves both iOS and Android clients.
    /// </summary>
    [AllowAnonymous]
    public class ReceptionistController : ApiController
    {
        private static readonly Logger Log = LogManager.GetCurrentClassLogger();

        static ReceptionistController()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        private static string GetStripeKey()
        {
            // The live server config carries the secret under Stripe_Secret_Key
            // (merged from the previous deployment), while Web.config names it
            // Stripe_Account and ships a REPLACE_ON_SERVER placeholder when the
            // GitHub secret is empty. Accept every known name and ignore
            // placeholders, otherwise Stripe calls fail with an empty API key
            // and the apps only show "could not connect to Stripe billing".
            string[] names =
            {
                "Stripe_Account", "Stripe_Secret_Key", "StripeSecretKey",
                "STRIPE_SECRET_KEY", "Stripe_Api_Key"
            };
            foreach (var name in names)
            {
                var value = ConfigurationManager.AppSettings[name]
                    ?? Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrWhiteSpace(value)
                    && value.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) < 0
                    && !value.StartsWith("__", StringComparison.Ordinal))
                {
                    return value.Trim();
                }
            }
            return string.Empty;
        }

        private static bool HasPaidSubscription(ReceptionistTenantRecord tenant)
        {
            if (tenant == null || string.IsNullOrWhiteSpace(tenant.PlanId)) return false;
            if (string.Equals(tenant.PlanId, "free", StringComparison.OrdinalIgnoreCase)) return false;
            if (tenant.PaymentFailed) return false;
            if (tenant.SubscriptionStatus == "canceled" || tenant.SubscriptionStatus == "unpaid"
                || tenant.SubscriptionStatus == "incomplete_expired") return false;
            // Legacy paid tenants have no PaidUntilUtc yet; new payments set it (+1 month).
            if (tenant.PaidUntilUtc.HasValue && tenant.PaidUntilUtc.Value <= DateTime.UtcNow) return false;
            return tenant.MinutesUsed < tenant.MinutesLimit;
        }

        private static bool IsPlaceholder(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                || value.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0
                || value.Trim().StartsWith("__", StringComparison.Ordinal);
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            var diff = 0;
            for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private bool IsAppApiKeyValid()
        {
            // Fail closed: a missing/placeholder server Api-Key must not turn
            // the shared app key check into an open door.
            var expected = ConfigurationManager.AppSettings["Api-Key"];
            if (IsPlaceholder(expected)) return false;
            IEnumerable<string> vals;
            if (Request.Headers.TryGetValues("Api-Key", out vals))
            {
                var first = vals.FirstOrDefault();
                if (FixedTimeEquals(first, expected.Trim())) return true;
            }
            return false;
        }

        private string ProvidedTenantApiKey()
        {
            IEnumerable<string> vals;
            return Request.Headers.TryGetValues("x-api-key", out vals)
                ? vals.FirstOrDefault()
                : null;
        }

        // JSON error body for every Receptionist auth/store failure. The
        // apps only see the HTTP status today (401 with an empty body reads
        // as a generic "No connection"); a stable error code lets them tell
        // "log in again to recover your tenant" apart from a server outage
        // and, crucially, keep the stored tenant link on 503 instead of
        // unlinking it as if the tenant were gone.
        private IHttpActionResult JsonError(HttpStatusCode status, string error, string message,
            string action = null)
        {
            // "action" is additive: newer apps can route the user (e.g.
            // straight to sign-in) instead of showing a dead-end error.
            return Content(status, new { error = error, message = message, action = action });
        }

        private IHttpActionResult TenantUnauthorized()
        {
            return JsonError(HttpStatusCode.Unauthorized, "tenant_unauthorized",
                "Please sign in again to access your Receptionist account.",
                "sign_in");
        }

        // Owner identifiers carried by a VALID login token
        // (Authorization: Bearer ...). HostAuthenticationFilter validates
        // the OAuth token before this controller runs even though the
        // controller is AllowAnonymous, so an authenticated identity here
        // is proof of login; an absent/expired/forged token leaves the
        // identity unauthenticated. Includes name, e-mail and subject id
        // because tenants were provisioned with different owner formats
        // over time (login, e-mail, device id).
        private List<string> AuthenticatedOwnerIds()
        {
            var ids = new List<string>();
            if (User == null || User.Identity == null || !User.Identity.IsAuthenticated)
                return ids;
            Action<string> add = value =>
            {
                if (!string.IsNullOrWhiteSpace(value)
                    && !ids.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase))
                    ids.Add(value.Trim());
            };
            add(User.Identity.Name);
            var claimsIdentity = User.Identity as ClaimsIdentity;
            if (claimsIdentity != null)
            {
                foreach (var claim in claimsIdentity.Claims)
                {
                    if (claim.Type == ClaimTypes.Email || claim.Type == "email"
                        || claim.Type == ClaimTypes.Name || claim.Type == "name"
                        || claim.Type == ClaimTypes.NameIdentifier || claim.Type == "sub")
                        add(claim.Value);
                }
            }
            return ids;
        }

        // A valid login Bearer token whose identity matches the TENANT's
        // stored owner. Comparing against the request body's UserId (the
        // previous check) rejected legitimate recovery whenever the app
        // sent a different owner format than the one the tenant was
        // created with, and it is the stored owner that must be matched.
        private bool BearerMatchesTenantOwner(ReceptionistTenantRecord tenant,
            List<string> authenticatedIds = null)
        {
            if (tenant == null || string.IsNullOrWhiteSpace(tenant.OwnerUserId))
                return false;
            return (authenticatedIds ?? AuthenticatedOwnerIds()).Any(id =>
                string.Equals(id, tenant.OwnerUserId.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private bool HasValidTenantKey(ReceptionistTenantRecord tenant)
        {
            var provided = ProvidedTenantApiKey();
            return tenant != null
                && !string.IsNullOrWhiteSpace(provided)
                && FixedTimeEquals(provided.Trim(), tenant.ApiKey);
        }

        private ReceptionistTenantRecord AuthorizeTenant(string tenantId)
        {
            var tenant = ReceptionistStore.Instance.GetTenant(tenantId);
            if (tenant == null) return null;

            // Tenant access requires the per-tenant x-api-key OR a valid
            // login Bearer token matching the tenant owner. The shared app
            // Api-Key (embedded in every app install) alone must never
            // grant access to an arbitrary tenant, and neither may a
            // UserId in a request body. The Bearer alternative is what
            // lets an install whose stored x-api-key is stale or missing
            // keep working (and recover the key via provision) instead of
            // failing every tenant route with 401 "No connection".
            if (HasValidTenantKey(tenant) || BearerMatchesTenantOwner(tenant))
                return tenant;

            return null;
        }

        // Proof that the caller owns an existing tenant, for provisioning /
        // recovery: either the tenant's own x-api-key, or an authenticated
        // OAuth identity matching the tenant's stored owner. The shared
        // app Api-Key + a guessed UserId is NOT proof and must not
        // disclose the existing tenant or its ApiKey.
        private bool HasTenantOwnershipProof(ReceptionistTenantRecord tenant,
            List<string> authenticatedIds = null)
        {
            return HasValidTenantKey(tenant) || BearerMatchesTenantOwner(tenant, authenticatedIds);
        }

        // ---- Self-heal helpers for stale/device tenant owners ----
        // Historically OwnerUserId is whatever the app sent as user_id at
        // first provision: login, e-mail, phone, iOS identifierForVendor
        // GUID or "android-<ANDROID_ID>". A login token instead carries
        // the AspNetUsers UserName + Id GUID (OWIN opaque token, not a
        // JWT; e-mail claim only when IdentityUser.Email is set), so a
        // perfectly valid sign-in often does not literally match the
        // stored owner. That mismatch must self-heal for the signed-in
        // user -- it must never disclose or hand over a tenant on the
        // shared app Api-Key + body UserId alone.

        private static bool LooksLikeEmail(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var v = value.Trim();
            var at = v.IndexOf('@');
            return at > 0 && at < v.Length - 1 && v.IndexOf('.', at) > at + 1
                && v.IndexOf(' ') < 0;
        }

        // Owner formats that are not a login identity: safe to relink to a
        // signed-in account when an independent identifier (account /
        // Stripe e-mail, account Stripe ids) proves it is theirs.
        private static bool IsDeviceLikeOwner(string owner)
        {
            if (string.IsNullOrWhiteSpace(owner)) return true;
            var o = owner.Trim();
            if (o.StartsWith("android-", StringComparison.OrdinalIgnoreCase)
                || o.StartsWith("ios-", StringComparison.OrdinalIgnoreCase)
                || string.Equals(o, "default-twilio", StringComparison.OrdinalIgnoreCase))
                return true;
            Guid guid;
            return Guid.TryParse(o, out guid);
        }

        private static string OwnerFormat(string owner)
        {
            if (string.IsNullOrWhiteSpace(owner)) return "empty";
            if (LooksLikeEmail(owner)) return "email";
            if (IsDeviceLikeOwner(owner)) return "device/guid";
            return "login/other";
        }

        private bool HasAuthorizationHeader()
        {
            return Request != null && Request.Headers != null
                && Request.Headers.Authorization != null
                && !string.IsNullOrWhiteSpace(Request.Headers.Authorization.Parameter);
        }

        // Can this signed-in account safely claim/relink a tenant whose
        // stored owner does not match the login? Only on independent
        // server-side proof, never on body user_id/e-mail:
        //  1. the account row (AspNetUserDetails) for the authenticated
        //     user points at the same Stripe customer/subscription, or
        //  2. the tenant's Stripe customer e-mail equals an e-mail the
        //     authenticated account is known by (token claim, user name
        //     or account row), and the stored owner is not a different
        //     e-mail address (a different account identity).
        // stripeCheckInconclusive is set when a paid tenant could not be
        // checked because Stripe was transiently unreachable, so the
        // caller can ask for a retry instead of stranding the
        // subscription on the old tenant by creating a fresh one.
        private bool CanRelinkTenantToLogin(ReceptionistTenantRecord tenant,
            ReceptionistStore.ReceptionistAccountLinkage linkage,
            List<string> authenticatedEmails, out bool stripeCheckInconclusive)
        {
            stripeCheckInconclusive = false;
            if (tenant == null) return false;

            if (linkage != null)
            {
                if (!string.IsNullOrWhiteSpace(linkage.StripeCustomerId)
                    && string.Equals(linkage.StripeCustomerId.Trim(), tenant.StripeCustomerId,
                        StringComparison.Ordinal))
                    return true;
                if (!string.IsNullOrWhiteSpace(linkage.StripeSubscriptionId)
                    && string.Equals(linkage.StripeSubscriptionId.Trim(), tenant.StripeSubscriptionId,
                        StringComparison.Ordinal))
                    return true;
            }

            var hasStripeIds = !string.IsNullOrWhiteSpace(tenant.StripeCustomerId)
                || (!string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
                    && tenant.StripeSubscriptionId.StartsWith("sub_", StringComparison.Ordinal));
            if (!hasStripeIds || authenticatedEmails == null || authenticatedEmails.Count == 0)
                return false;
            // A different e-mail owner is a different account: even a
            // Stripe e-mail match must not steal that tenant.
            if (LooksLikeEmail(tenant.OwnerUserId)
                && !authenticatedEmails.Contains(tenant.OwnerUserId.Trim(),
                    StringComparer.OrdinalIgnoreCase))
                return false;

            var stripeKey = GetStripeKey();
            if (string.IsNullOrWhiteSpace(stripeKey))
            {
                Log.Warn("Receptionist provision: Stripe key not configured; cannot verify "
                    + "existing tenant " + tenant.TenantId + " for relink.");
                return false;
            }

            try
            {
                StripeConfiguration.ApiKey = stripeKey;
                var customerId = tenant.StripeCustomerId;
                if (string.IsNullOrWhiteSpace(customerId)
                    && tenant.StripeSubscriptionId.StartsWith("sub_", StringComparison.Ordinal))
                {
                    var sub = new SubscriptionService().Get(tenant.StripeSubscriptionId.Trim());
                    customerId = sub != null ? sub.CustomerId : null;
                }
                if (string.IsNullOrWhiteSpace(customerId)) return false;
                var customer = new CustomerService().Get(customerId.Trim());
                if (customer == null) return false;
                var deleted = customer.RawJObject != null
                    && customer.RawJObject["deleted"] != null
                    && (bool)customer.RawJObject["deleted"];
                if (deleted || string.IsNullOrWhiteSpace(customer.Email)) return false;
                return authenticatedEmails.Contains(customer.Email.Trim(),
                    StringComparer.OrdinalIgnoreCase);
            }
            catch (StripeException ex)
            {
                var status = (int)ex.HttpStatusCode;
                // 404 = customer/subscription gone (conclusive no match);
                // 401/403 = server Stripe config problem (retrying will
                // not help, do not block the signed-in user). 429/5xx are
                // transient: ask for a retry rather than strand a paid
                // subscription.
                stripeCheckInconclusive = status == 429 || status >= 500;
                Log.Warn(ex, "Receptionist provision: Stripe relink check failed for tenant "
                    + tenant.TenantId + " (HTTP " + status + ").");
                return false;
            }
            catch (Exception ex)
            {
                stripeCheckInconclusive = true;
                Log.Warn(ex, "Receptionist provision: Stripe relink check failed for tenant "
                    + tenant.TenantId + ".");
                return false;
            }
        }

        // Discovery counterpart of CanRelinkTenantToLogin for the case
        // where the body user_id does not point at the old tenant at all
        // (e.g. app now sends the login, old tenant owner is a device
        // id): find a tenant through the account's Stripe ids (DB only)
        // or through a Stripe customer registered with the authenticated
        // account's e-mail. Best-effort: failures return null and the
        // caller creates a fresh tenant for the login, so a Stripe
        // outage never blocks sign-in provisioning.
        private ReceptionistTenantRecord FindRelinkableTenantForLogin(
            ReceptionistStore.ReceptionistAccountLinkage linkage,
            List<string> authenticatedEmails)
        {
            try
            {
                if (linkage != null)
                {
                    var byCustomer = ReceptionistStore.Instance
                        .FindTenantByStripeCustomerId(linkage.StripeCustomerId);
                    if (byCustomer != null) return byCustomer;
                    var bySubscription = ReceptionistStore.Instance
                        .FindTenantByStripeSubscriptionId(linkage.StripeSubscriptionId);
                    if (bySubscription != null) return bySubscription;
                }

                if (authenticatedEmails == null || authenticatedEmails.Count == 0)
                    return null;
                var stripeKey = GetStripeKey();
                if (string.IsNullOrWhiteSpace(stripeKey)) return null;
                StripeConfiguration.ApiKey = stripeKey;
                foreach (var email in authenticatedEmails)
                {
                    var customers = new CustomerService().List(new CustomerListOptions
                    {
                        Email = email,
                        Limit = 10
                    });
                    if (customers == null || customers.Data == null) continue;
                    foreach (var customer in customers.Data)
                    {
                        var tenant = ReceptionistStore.Instance
                            .FindTenantByStripeCustomerId(customer.Id);
                        if (tenant == null) continue;
                        // Never take a tenant owned by a different e-mail.
                        if (LooksLikeEmail(tenant.OwnerUserId)
                            && !authenticatedEmails.Contains(tenant.OwnerUserId.Trim(),
                                StringComparer.OrdinalIgnoreCase))
                            continue;
                        return tenant;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn(ex, "Receptionist provision: relinkable-tenant discovery failed; "
                    + "continuing without it.");
            }
            return null;
        }

        private ReceptionistTenantRecord RelinkTenantOwner(
            ReceptionistTenantRecord tenant, string canonicalOwner, string reason)
        {
            if (tenant != null && !string.IsNullOrWhiteSpace(canonicalOwner)
                && !string.Equals(tenant.OwnerUserId, canonicalOwner,
                    StringComparison.OrdinalIgnoreCase))
            {
                Log.Info("Receptionist provision: relinking tenant " + tenant.TenantId
                    + " owner format " + OwnerFormat(tenant.OwnerUserId)
                    + " to signed-in login (" + reason + ").");
                tenant.OwnerUserId = canonicalOwner;
                ReceptionistStore.Instance.SaveTenant(tenant);
            }
            return tenant;
        }

        private string GetPublicHostBaseUrl()
        {
            var httpRequest = HttpContext.Current != null ? HttpContext.Current.Request : null;
            var forwardedHost = httpRequest != null ? httpRequest.Headers["X-Forwarded-Host"] : null;
            // AWS terminates TLS at the load balancer. Public callbacks and
            // Twilio Media Streams must always use the externally reachable
            // HTTPS host, regardless of the internal IIS request scheme.
            if (!string.IsNullOrWhiteSpace(forwardedHost))
                return "https://" + forwardedHost.Split(',')[0].Trim().TrimEnd('/');

            var host = ConfigurationManager.AppSettings["HostUrl"];
            if (IsPlaceholder(host)) host = Environment.GetEnvironmentVariable("HOST_URL");
            if (!IsPlaceholder(host))
            {
                Uri configured;
                if (Uri.TryCreate(host.Trim(), UriKind.Absolute, out configured))
                    return "https://" + configured.Authority;
            }

            if (Request != null && Request.RequestUri != null)
            {
                var requestScheme = Request.RequestUri.IsLoopback ? Request.RequestUri.Scheme : "https";
                return requestScheme + "://" + Request.RequestUri.Authority;
            }
            return "https://api-mobile-eu.propertiesplatform.com";
        }

        // =========================================================================
        // 1. Tenant Provisioning & Config (iOS & Android)
        // =========================================================================

        [HttpPost]
        [Route("api/tenants/provision")]
        public IHttpActionResult ProvisionTenant([FromBody] ReceptionistProvisionRequest req)
        {
            try
            {
                var authenticatedIds = AuthenticatedOwnerIds();
                var hasBearer = authenticatedIds.Count > 0;
                // Canonical owner for anything this login creates/claims:
                // the token's user name, never a body-supplied user_id.
                var canonicalOwner = hasBearer ? authenticatedIds[0] : null;
                var bodyOwnerId = req != null && !string.IsNullOrWhiteSpace(req.UserId)
                    ? req.UserId.Trim()
                    : null;
                // NOTE: req.Email is deliberately never used as ownership
                // proof -- it is an unauthenticated body value. Only the
                // token and server-side account/Stripe records count.

                // Bridge token identifiers to every owner format this
                // account may have provisioned with (e-mail/phone/GUID
                // from the account tables). Best-effort, never throws.
                var linkage = hasBearer
                    ? ReceptionistStore.Instance.GetAccountLinkage(authenticatedIds)
                    : null;
                var ownerIds = linkage != null ? linkage.OwnerIds : authenticatedIds;
                var authenticatedEmails = ownerIds
                    .Where(LooksLikeEmail)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (linkage != null && LooksLikeEmail(linkage.Email)
                    && !authenticatedEmails.Contains(linkage.Email.Trim(),
                        StringComparer.OrdinalIgnoreCase))
                    authenticatedEmails.Add(linkage.Email.Trim());

                // 1) Tenant already owned by this login (any known format).
                ReceptionistTenantRecord existing = null;
                foreach (var id in ownerIds)
                {
                    existing = ReceptionistStore.Instance.GetTenantByOwner(id);
                    if (existing != null) break;
                }

                // Tenant the body user_id points at, if it is a different
                // one (stale/device owner from an earlier install).
                ReceptionistTenantRecord bodyTenant = null;
                if (bodyOwnerId != null
                    && !ownerIds.Contains(bodyOwnerId, StringComparer.OrdinalIgnoreCase))
                    bodyTenant = ReceptionistStore.Instance.GetTenantByOwner(bodyOwnerId);

                if (existing != null)
                {
                    // A fresh free tenant under the login must not shadow
                    // the paid tenant this device/account actually used:
                    // if the body tenant is paid, the login tenant is
                    // not, and the paid one is provably this account's,
                    // return the paid one so the app links to it. Its
                    // owner is left unchanged here (the login already has
                    // a tenant row; the app links by tenant id + key).
                    if (hasBearer && bodyTenant != null
                        && !string.Equals(bodyTenant.TenantId, existing.TenantId,
                            StringComparison.OrdinalIgnoreCase)
                        && HasPaidSubscription(bodyTenant)
                        && !HasPaidSubscription(existing))
                    {
                        bool inconclusive;
                        if (CanRelinkTenantToLogin(bodyTenant, linkage,
                                authenticatedEmails, out inconclusive))
                        {
                            Log.Info("Receptionist provision: returning paid tenant "
                                + bodyTenant.TenantId + " (owner format "
                                + OwnerFormat(bodyTenant.OwnerUserId)
                                + ") instead of free login tenant " + existing.TenantId + ".");
                            return Ok(BuildTenantInfo(
                                ApplyProvisionCountry(bodyTenant, req), true));
                        }
                    }
                    // Normalise a variant owner format (e-mail/phone/GUID)
                    // to the login user name so future Bearer-only calls
                    // match without account-table lookups.
                    RelinkTenantOwner(existing, canonicalOwner, "owner format variant");
                    return Ok(BuildTenantInfo(ApplyProvisionCountry(existing, req), true));
                }

                if (bodyTenant != null)
                {
                    // The install still holds the tenant's own key: proof
                    // enough, and with a login present relink the stale
                    // owner to it so the tenant survives reinstalls.
                    if (HasValidTenantKey(bodyTenant))
                    {
                        RelinkTenantOwner(bodyTenant, canonicalOwner, "tenant key + login");
                        return Ok(BuildTenantInfo(
                            ApplyProvisionCountry(bodyTenant, req), true));
                    }

                    if (!hasBearer)
                    {
                        // Shared app Api-Key + body UserId alone must never
                        // disclose or hand over an existing tenant. The
                        // only safe recovery is signing in (or the tenant
                        // key). Distinguish an expired sign-in in the
                        // message; the error code stays stable for apps.
                        return JsonError(HttpStatusCode.Unauthorized,
                            "tenant_recovery_requires_login",
                            HasAuthorizationHeader()
                                ? "Your sign-in has expired. Please sign in again, then reopen My Receptionist -- your account will be recovered automatically."
                                : "Please sign in, then reopen My Receptionist -- your existing account will be recovered automatically.",
                            "sign_in");
                    }

                    // Signed in, but the stored owner is a device id or
                    // another stale format that does not match the login.
                    // This used to dead-end in 401
                    // tenant_recovery_requires_login even though the user
                    // WAS signed in. Self-heal instead: relink the old
                    // tenant (preserving subscription/customer/config)
                    // when server-side proof says it is this account's;
                    // otherwise fall through and create a fresh tenant
                    // for the login, leaving the old tenant untouched --
                    // never steal another user's tenant.
                    bool stripeInconclusive;
                    if (CanRelinkTenantToLogin(bodyTenant, linkage,
                            authenticatedEmails, out stripeInconclusive))
                    {
                        RelinkTenantOwner(bodyTenant, canonicalOwner,
                            "account/Stripe linkage");
                        return Ok(BuildTenantInfo(
                            ApplyProvisionCountry(bodyTenant, req), true));
                    }
                    if (stripeInconclusive)
                    {
                        return JsonError(HttpStatusCode.ServiceUnavailable,
                            "receptionist_unavailable",
                            "We could not verify your existing subscription just now. Please retry in a moment -- your account and subscription are safe.",
                            "retry");
                    }
                    Log.Warn("Receptionist provision: signed-in user has no tenant; body "
                        + "user_id points at tenant " + bodyTenant.TenantId
                        + " with owner format " + OwnerFormat(bodyTenant.OwnerUserId)
                        + " that could not be proven theirs. Creating a fresh tenant "
                        + "for the login and leaving that tenant untouched.");
                    // fall through to creation for the login
                }
                else if (hasBearer)
                {
                    // No tenant under the login and none under the body
                    // user_id: the old tenant may still exist under a
                    // device owner the app no longer sends. Preserve it
                    // when the account/Stripe records identify it.
                    var relinkable = FindRelinkableTenantForLogin(
                        linkage, authenticatedEmails);
                    if (relinkable != null)
                    {
                        RelinkTenantOwner(relinkable, canonicalOwner,
                            "account/Stripe discovery");
                        return Ok(BuildTenantInfo(
                            ApplyProvisionCountry(relinkable, req), true));
                    }
                }

                // No existing tenant to recover: creating one still
                // requires either a valid login Bearer token or the
                // shared app Api-Key (legacy installs that provision
                // before login). A bare UserId with neither creates
                // nothing.
                if (!hasBearer && !IsAppApiKeyValid())
                {
                    return JsonError(HttpStatusCode.Unauthorized, "unauthorized",
                        "Please sign in to set up your Receptionist account.",
                        "sign_in");
                }

                // With a Bearer token the tenant owner is the
                // authenticated identity, never an arbitrary body UserId,
                // so a caller cannot create/claim a tenant for someone
                // else. Without one (legacy shared-key provision) keep
                // the previous body-UserId behaviour.
                var ownerId = hasBearer ? canonicalOwner : bodyOwnerId;
                var tenant = ReceptionistStore.Instance.ProvisionOrGetByOwner(
                    ownerId,
                    req != null ? req.BusinessName : null,
                    req != null ? req.OwnerName : null,
                    req != null ? req.Phone : null,
                    req != null ? req.Language : null);
                return Ok(BuildTenantInfo(ApplyProvisionCountry(tenant, req), true));
            }
            catch (Exception ex)
            {
                // Store/SQL failure must not look like "tenant gone" (401
                // makes the apps unlink and lose the tenant key). 503
                // JSON tells them to keep the link and retry.
                Log.Error(ex, "Receptionist provision failed");
                return JsonError(HttpStatusCode.ServiceUnavailable,
                    "receptionist_unavailable",
                    "Receptionist is temporarily unavailable. Please retry in a moment.",
                    "retry");
            }
        }

        private ReceptionistTenantRecord ApplyProvisionCountry(
            ReceptionistTenantRecord tenant, ReceptionistProvisionRequest req)
        {
            var provisionCountry = ReceptionistStore.NormalizeCountry(req != null ? req.Country : null);
            if (provisionCountry != null)
            {
                tenant.Country = provisionCountry;
                tenant.Region = ReceptionistStore.RegionForCountry(provisionCountry);
                ReceptionistStore.Instance.SaveTenant(tenant);
            }
            return tenant;
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}")]
        public IHttpActionResult GetTenant(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            return Ok(BuildTenantInfo(tenant, false));
        }

        [HttpPut]
        [Route("api/tenants/{tenantId}/config")]
        public IHttpActionResult SaveConfig(string tenantId, [FromBody] ReceptionistConfigDto config)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            if (config == null) return BadRequest("Missing config body.");

            if (string.IsNullOrWhiteSpace(config.VoiceName))
            {
                config.VoiceName = tenant.Config != null && !string.IsNullOrWhiteSpace(tenant.Config.VoiceName)
                    ? tenant.Config.VoiceName
                    : "Aoede";
            }
            if (string.IsNullOrWhiteSpace(config.VoiceLanguage))
            {
                config.VoiceLanguage = tenant.Config != null && !string.IsNullOrWhiteSpace(tenant.Config.VoiceLanguage)
                    ? tenant.Config.VoiceLanguage
                    : "pt-BR";
            }
            if (string.IsNullOrWhiteSpace(config.Mode))
            {
                config.Mode = tenant.Config != null && !string.IsNullOrWhiteSpace(tenant.Config.Mode)
                    ? tenant.Config.Mode
                    : "manual";
            }

            config.Mode = config.Mode.Trim().ToLowerInvariant();
            if (config.Mode != "manual" && config.Mode != "auto" && config.Mode != "calendar")
                return BadRequest("Invalid mode.");
            // Paid gate: Auto / Auto Calendar require a paid subscription.
            if (config.Mode != "manual" && !HasPaidSubscription(tenant))
            {
                return Content((HttpStatusCode)402, new
                {
                    error = "payment_required",
                    message = "A paid AI Receptionist subscription is required to enable Auto or Auto Calendar mode.",
                    plan = tenant.PlanId ?? "free"
                });
            }

            tenant.Config = config;
            ReceptionistStore.Instance.SaveTenant(tenant);
            return Ok(new { saved = true, config = tenant.Config });
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/push-token")]
        public IHttpActionResult RegisterPushToken(string tenantId, [FromBody] ReceptionistPushTokenRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            if (req == null || string.IsNullOrWhiteSpace(req.Token)) return BadRequest("Token is required.");

            var platform = (req.Platform ?? "ios").Trim().ToLowerInvariant();
            if (platform == "android")
                tenant.FcmToken = req.Token.Trim();
            else
                tenant.ApnsToken = req.Token.Trim();

            ReceptionistStore.Instance.SaveTenant(tenant);
            return Ok(new { registered = true, platform = platform });
        }

        // =========================================================================
        // 2. Natural Gemini 4 Live Voices, Previews & Ephemeral Tokens
        // =========================================================================

        [HttpGet]
        [Route("api/tenants/{tenantId}/voices")]
        public IHttpActionResult ListVoices(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            return Ok(ReceptionistStore.CuratedVoices);
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/live-token")]
        public async Task<IHttpActionResult> CreateLiveToken(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            // Paid gate: a live AI token for Auto / Auto Calendar needs a paid,
            // unexpired subscription with minutes left. Manual-mode testing is
            // not gated here; enabling Auto is gated in SaveConfig (402).
            if (tenant.Config != null
                && !string.Equals(tenant.Config.Mode, "manual", StringComparison.OrdinalIgnoreCase)
                && !HasPaidSubscription(tenant))
            {
                return Content((HttpStatusCode)402, new
                {
                    error = "payment_required",
                    message = "A paid AI Receptionist subscription is required to enable Auto or Auto Calendar mode.",
                    plan = tenant.PlanId ?? "free"
                });
            }

            try
            {
                var tokenResp = await GeminiLiveHelper.CreateEphemeralTokenAsync(tenant.Config);
                return Ok(tokenResp);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to create Gemini Live ephemeral token.");
                return Content(HttpStatusCode.BadGateway, new { error = ex.Message });
            }
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/voice-preview")]
        public async Task<HttpResponseMessage> VoicePreview(string tenantId, [FromBody] ReceptionistVoicePreviewRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Request.CreateResponse(HttpStatusCode.Unauthorized);

            var voice = (req != null && !string.IsNullOrWhiteSpace(req.VoiceName))
                ? req.VoiceName
                : (tenant.Config != null ? tenant.Config.VoiceName : "Aoede");
            var lang = (req != null && !string.IsNullOrWhiteSpace(req.Language))
                ? req.Language
                : (tenant.Config != null ? tenant.Config.VoiceLanguage : "pt-BR");
            var text = (req != null && !string.IsNullOrWhiteSpace(req.Text))
                ? req.Text
                : (!string.IsNullOrWhiteSpace(GeminiLiveHelper.EffectiveGreeting(tenant.Config))
                    ? GeminiLiveHelper.EffectiveGreeting(tenant.Config)
                    : GeminiLiveHelper.StandardGreeting(lang));

            try
            {
                var wavBytes = await GeminiLiveHelper.SynthesizePreviewWavAsync(voice, lang, text);
                var resp = Request.CreateResponse(HttpStatusCode.OK);
                resp.Content = new ByteArrayContent(wavBytes);
                resp.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
                return resp;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Gemini voice preview generation failed.");
                return Request.CreateResponse(HttpStatusCode.BadGateway, new { error = ex.Message });
            }
        }

        // =========================================================================
        // 3. Calls, Bookings, Forwarding & Google Calendar
        // =========================================================================

        [HttpGet]
        [Route("api/tenants/{tenantId}/calls")]
        public IHttpActionResult ListCalls(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            return Ok(ReceptionistStore.Instance.ListCalls(tenant.TenantId));
        }

        [HttpPatch]
        [Route("api/tenants/{tenantId}/calls/{callId}")]
        public IHttpActionResult UpdateCallStatus(string tenantId, string callId, [FromBody] ReceptionistUpdateCallStatusRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            if (req == null || string.IsNullOrWhiteSpace(req.Status)) return BadRequest("Status required.");

            var updated = ReceptionistStore.Instance.UpdateCallStatus(tenant.TenantId, callId, req.Status);
            if (!updated) return NotFound();
            return Ok(new { updated = true, status = req.Status });
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}/bookings")]
        public IHttpActionResult ListBookings(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            return Ok(ReceptionistStore.Instance.ListBookings(tenant.TenantId));
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}/forwarding")]
        public IHttpActionResult GetForwarding(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            var number = string.IsNullOrWhiteSpace(tenant.TwilioNumber)
                ? ReceptionistStore.DefaultTwilioNumber()
                : tenant.TwilioNumber;

            var delay = tenant.Config != null && tenant.Config.RingDelaySeconds > 0 ? tenant.Config.RingDelaySeconds : 15;
            var payload = new ReceptionistForwardingDto
            {
                ForwardingNumber = number,
                CodeWhenNoAnswer = "*61*" + number + "**" + delay + "#",
                CodeAlways = "*21*" + number + "#",
                DisableCode = "##002#"
            };
            return Ok(payload);
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}/forwarding/verify")]
        public IHttpActionResult VerifyForwarding(string tenantId, [FromUri] string since = null)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            DateTime sinceUtc;
            if (!DateTime.TryParse(since, out sinceUtc))
                sinceUtc = DateTime.UtcNow.AddMinutes(-15);
            else
                sinceUtc = sinceUtc.ToUniversalTime();

            var verified = ReceptionistStore.Instance.HasCallSince(tenant.TenantId, sinceUtc);
            return Ok(new { verified = verified });
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}/calendar/google/url")]
        public IHttpActionResult GetGoogleCalendarUrl(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            var clientId = ConfigurationManager.AppSettings["GoogleAppId"] ?? "";
            var redirectUri = GetPublicHostBaseUrl() + "/api/tenants/" + Uri.EscapeDataString(tenant.TenantId) + "/calendar/google/callback";
            var url = "https://accounts.google.com/o/oauth2/v2/auth"
                + "?client_id=" + Uri.EscapeDataString(clientId)
                + "&redirect_uri=" + Uri.EscapeDataString(redirectUri)
                + "&response_type=code"
                + "&scope=" + Uri.EscapeDataString("https://www.googleapis.com/auth/calendar.events")
                + "&access_type=offline&prompt=consent";
            return Ok(new { url = url });
        }

        // =========================================================================
        // 4. Billing (Stripe.net 39 + Brazilian PIX)
        // =========================================================================

        [HttpGet]
        [Route("api/billing/plans")]
        public IHttpActionResult ListPlans([FromUri] string country = null)
        {
            return Ok(ReceptionistStore.PlansForCountry(country));
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}/billing/usage")]
        public IHttpActionResult GetUsage(string tenantId)
        {
            try
            {
                var tenant = AuthorizeTenant(tenantId);
                if (tenant == null) return TenantUnauthorized();
                var left = Math.Max(0, tenant.MinutesLimit - tenant.MinutesUsed);
                var isPaid = HasPaidSubscription(tenant);
                return Ok(new ReceptionistUsageDto
                {
                    Allowed = isPaid,
                    Reason = isPaid ? null : (tenant.PaymentFailed ? "payment_failed" : (left <= 0 && !string.Equals(tenant.PlanId, "free", StringComparison.OrdinalIgnoreCase) ? "minutes_exhausted" : "payment_required")),
                    Plan = tenant.PlanId ?? "free",
                    MinutesUsed = tenant.MinutesUsed,
                    MinutesLeft = left,
                    Upgraded = isPaid,
                    PaymentFailed = tenant.PaymentFailed,
                    SubscriptionStatus = tenant.SubscriptionStatus,
                    PaidUntilUtc = tenant.PaidUntilUtc,
                    CancelAtPeriodEnd = tenant.CancelAtPeriodEnd,
                    Country = tenant.Country,
                    Region = tenant.Region ?? ReceptionistStore.RegionForCountry(tenant.Country)
                });
            }
            catch (Exception ex)
            {
                // Usage errors are always JSON: 401 tenant_unauthorized
                // above, 503 here for store/SQL failures (never an empty
                // or HTML 500 the apps render as "No connection", and
                // never 401, which would make them unlink the tenant).
                Log.Error(ex, "Receptionist usage failed");
                return JsonError(HttpStatusCode.ServiceUnavailable,
                    "receptionist_unavailable",
                    "Receptionist is temporarily unavailable. Please retry.");
            }
        }

        private static string ResolveCountry(ReceptionistTenantRecord tenant, string requested)
        {
            return ReceptionistStore.NormalizeCountry(requested)
                ?? (tenant != null ? ReceptionistStore.NormalizeCountry(tenant.Country) : null)
                ?? "BR";
        }

        private static Dictionary<string, string> BillingMetadata(ReceptionistTenantRecord tenant, ReceptionistPlanDto plan, string country)
        {
            return new Dictionary<string, string>
            {
                { "tenant_id", tenant.TenantId },
                { "plan_id", plan.Id },
                { "tier", plan.Tier ?? plan.Id },
                { "region", plan.Region ?? ReceptionistStore.RegionForCountry(country) },
                { "country", ReceptionistStore.NormalizeCountry(country) ?? plan.Country ?? "BR" },
                { "product", "ai_receptionist" }
            };
        }

        // Native (iOS PaymentSheet): real monthly Subscription, default_incomplete.
        // Returns the first invoice's PaymentIntent client secret, so the existing
        // PaymentSheet flow is unchanged; Stripe then auto-renews monthly.
        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/subscribe-native")]
        public IHttpActionResult SubscribeNative(string tenantId, [FromBody] ReceptionistCheckoutRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            var country = ResolveCountry(tenant, req != null ? req.Country : null);
            var plan = ReceptionistStore.FindPlan(req != null ? req.Plan : null, country);
            if (plan == null) return BadRequest("Invalid plan.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var customerId = EnsureStripeCustomer(tenant, req != null ? req.Email : null);
                tenant.Country = country;
                tenant.Region = plan.Region;

                var ekService = new EphemeralKeyService();
                var ek = ekService.Create(new EphemeralKeyCreateOptions
                {
                    Customer = customerId,
                    StripeVersion = "2020-08-27"
                });
                var ekSecret = ek.RawJObject != null && ek.RawJObject["secret"] != null
                    ? ek.RawJObject["secret"].ToString() : null;

                var subService = new SubscriptionService();
                Subscription subscription = null;

                // Reuse / change an existing subscription instead of duplicating it.
                if (!string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
                    && tenant.StripeSubscriptionId.StartsWith("sub_"))
                {
                    try { subscription = subService.Get(tenant.StripeSubscriptionId); }
                    catch { subscription = null; }
                    if (subscription != null && (subscription.Status == "canceled" || subscription.Status == "incomplete_expired"))
                        subscription = null;
                }

                if (subscription == null)
                {
                    var opts = new SubscriptionCreateOptions
                    {
                        Customer = customerId,
                        Items = new List<SubscriptionItemOptions>
                        {
                            new SubscriptionItemOptions { Price = plan.StripePriceId }
                        },
                        PaymentBehavior = "default_incomplete",
                        Metadata = BillingMetadata(tenant, plan, country),
                        Expand = new List<string> { "latest_invoice.payment_intent" }
                    };
                    opts.AddExtraParam("payment_settings[save_default_payment_method]", "on_subscription");
                    subscription = subService.Create(opts);
                }
                else if (!string.Equals(tenant.StripePriceId, plan.StripePriceId, StringComparison.Ordinal))
                {
                    // Plan change on the live subscription (prorated by Stripe).
                    var itemId = subscription.Items != null && subscription.Items.Data != null && subscription.Items.Data.Count > 0
                        ? subscription.Items.Data[0].Id : null;
                    var upd = new SubscriptionUpdateOptions
                    {
                        Items = new List<SubscriptionItemOptions>
                        {
                            new SubscriptionItemOptions { Id = itemId, Price = plan.StripePriceId }
                        },
                        // Re-subscribing / changing plan undoes a pending cancel.
                        CancelAtPeriodEnd = false,
                        Metadata = BillingMetadata(tenant, plan, country),
                        Expand = new List<string> { "latest_invoice.payment_intent" }
                    };
                    upd.AddExtraParam("proration_behavior", "create_prorations");
                    subscription = subService.Update(subscription.Id, upd);
                }
                else
                {
                    // Same plan: reuse as-is (no duplicate), just undo a
                    // pending cancel-at-period-end if the user re-subscribed.
                    if (subscription.CancelAtPeriodEnd)
                        subscription = subService.Update(subscription.Id,
                            new SubscriptionUpdateOptions { CancelAtPeriodEnd = false });
                    subscription = subService.Get(subscription.Id, new SubscriptionGetOptions
                    {
                        Expand = new List<string> { "latest_invoice.payment_intent" }
                    });
                }

                tenant.StripeSubscriptionId = subscription.Id;
                tenant.StripePriceId = plan.StripePriceId;
                tenant.SubscriptionStatus = subscription.Status;
                tenant.CancelAtPeriodEnd = subscription.CancelAtPeriodEnd;
                ReceptionistStore.Instance.SaveTenant(tenant);

                string piSecret = null;
                var raw = subscription.RawJObject;
                var invoice = raw != null ? raw["latest_invoice"] as JObject : null;
                var pi = invoice != null ? invoice["payment_intent"] as JObject : null;
                if (pi != null && pi["client_secret"] != null) piSecret = pi["client_secret"].ToString();

                return Ok(new
                {
                    customerId = customerId,
                    ephemeralKeySecret = ekSecret,
                    paymentIntentClientSecret = piSecret,
                    subscriptionId = subscription.Id,
                    status = subscription.Status,
                    plan = plan.Id,
                    region = plan.Region,
                    country = country,
                    currency = plan.Currency,
                    amount = plan.Amount,
                    minutes = plan.Minutes
                });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "SubscribeNative failed.");
                return Content(HttpStatusCode.BadGateway, new { error = ex.Message });
            }
        }

        // Hosted Checkout (Android): mode=subscription with the existing Price.
        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/checkout")]
        public IHttpActionResult CreateCheckout(string tenantId, [FromBody] ReceptionistCheckoutRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            var country = ResolveCountry(tenant, req != null ? req.Country : null);
            var plan = ReceptionistStore.FindPlan(req != null ? req.Plan : null, country);
            if (plan == null) return BadRequest("Invalid plan.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var customerId = EnsureStripeCustomer(tenant, req != null ? req.Email : null);
                tenant.Country = country;
                tenant.Region = plan.Region;

                // Never create a second subscription via Checkout: if one is
                // already live, change its price in place (prorated) instead.
                if (!string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
                    && tenant.StripeSubscriptionId.StartsWith("sub_"))
                {
                    Subscription existing = null;
                    try { existing = new SubscriptionService().Get(tenant.StripeSubscriptionId); }
                    catch { existing = null; }
                    if (existing != null && existing.Status != "canceled" && existing.Status != "incomplete_expired")
                    {
                        if (!string.Equals(tenant.StripePriceId, plan.StripePriceId, StringComparison.Ordinal)
                            || existing.CancelAtPeriodEnd)
                        {
                            var itemId = existing.Items != null && existing.Items.Data != null && existing.Items.Data.Count > 0
                                ? existing.Items.Data[0].Id : null;
                            var upd = new SubscriptionUpdateOptions
                            {
                                Items = new List<SubscriptionItemOptions>
                                {
                                    new SubscriptionItemOptions { Id = itemId, Price = plan.StripePriceId }
                                },
                                CancelAtPeriodEnd = false,
                                Metadata = BillingMetadata(tenant, plan, country)
                            };
                            upd.AddExtraParam("proration_behavior", "create_prorations");
                            existing = new SubscriptionService().Update(existing.Id, upd);
                        }
                        tenant.StripePriceId = plan.StripePriceId;
                        tenant.SubscriptionStatus = existing.Status;
                        tenant.CancelAtPeriodEnd = existing.CancelAtPeriodEnd;
                        ReceptionistStore.Instance.SaveTenant(tenant);
                        return Ok(new { url = (string)null, updated = true, subscriptionId = existing.Id, status = existing.Status, plan = plan.Id, region = plan.Region });
                    }
                }
                ReceptionistStore.Instance.SaveTenant(tenant);
                var sessionService = new SessionService();
                var session = sessionService.Create(new SessionCreateOptions
                {
                    Customer = customerId,
                    Mode = "subscription",
                    Metadata = BillingMetadata(tenant, plan, country),
                    SubscriptionData = new SessionSubscriptionDataOptions
                    {
                        Metadata = BillingMetadata(tenant, plan, country)
                    },
                    SuccessUrl = "serviceapp://billing-success?plan=" + Uri.EscapeDataString(plan.Id),
                    CancelUrl = "serviceapp://receptionist",
                    LineItems = new List<SessionLineItemOptions>
                    {
                        new SessionLineItemOptions { Quantity = 1, Price = plan.StripePriceId }
                    }
                });
                var checkoutUrl = session.RawJObject != null && session.RawJObject["url"] != null
                    ? session.RawJObject["url"].ToString()
                    : ("https://checkout.stripe.com/pay/" + session.Id);
                return Ok(new { url = checkoutUrl });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "CreateCheckout failed.");
                return Content(HttpStatusCode.BadGateway, new { error = ex.Message });
            }
        }

        // Pix Automático: hosted subscription enrollment that creates a recurring
        // bank mandate. This is deliberately separate from the legacy one-month
        // PIX PaymentIntent route below.
        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/pix-automatico")]
        public IHttpActionResult CreatePixAutomaticoCheckout(string tenantId, [FromBody] ReceptionistCheckoutRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();

            var country = ResolveCountry(tenant, req != null ? req.Country : null);
            if (!string.Equals(country, "BR", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Pix Automático is available only for Brazil.");
            var plan = ReceptionistStore.FindPlan(req != null ? req.Plan : null, "BR");
            if (plan == null || !string.Equals(plan.Currency, "BRL", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Invalid Brazil subscription plan.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var customerId = EnsureStripeCustomer(tenant, req != null ? req.Email : null);

                // Do not silently create a second subscription or replace the
                // payment method on an existing live subscription.
                if (!string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
                    && tenant.StripeSubscriptionId.StartsWith("sub_", StringComparison.Ordinal))
                {
                    Subscription existing = null;
                    try { existing = new SubscriptionService().Get(tenant.StripeSubscriptionId); }
                    catch (StripeException) { existing = null; }
                    if (existing != null && existing.Status != "canceled"
                        && existing.Status != "incomplete_expired")
                        return BadRequest("An existing subscription is already linked to this Receptionist. Manage or cancel it before enrolling Pix Automático.");
                }

                var sessionOptions = new SessionCreateOptions
                {
                    Customer = customerId,
                    Mode = "subscription",
                    PaymentMethodTypes = new List<string> { "pix" },
                    Metadata = BillingMetadata(tenant, plan, "BR"),
                    SubscriptionData = new SessionSubscriptionDataOptions
                    {
                        Metadata = BillingMetadata(tenant, plan, "BR")
                    },
                    SuccessUrl = "serviceapp://billing-success?plan=" + Uri.EscapeDataString(plan.Id) + "&payment_method=pix_automatico",
                    CancelUrl = "serviceapp://receptionist",
                    LineItems = new List<SessionLineItemOptions>
                    {
                        new SessionLineItemOptions { Quantity = 1, Price = plan.StripePriceId }
                    }
                };

                // Hosted Checkout collects the legal name and CPF/CNPJ directly from
                // the customer; Stripe attaches the tax ID to the Customer, not metadata.
                sessionOptions.AddExtraParam("tax_id_collection[enabled]", true);
                sessionOptions.AddExtraParam("name_collection[individual][enabled]", true);

                // Stripe Pix Automático requires a customer-authorized mandate.
                // The amount is the fixed monthly BRL plan amount; the start
                // date is four days ahead to clear Stripe's three-day minimum across time zones.
                sessionOptions.AddExtraParam("payment_method_options[pix][mandate_options][amount]", plan.AmountMinor);
                sessionOptions.AddExtraParam("payment_method_options[pix][mandate_options][amount_type]", "fixed");
                sessionOptions.AddExtraParam("payment_method_options[pix][mandate_options][currency]", "brl");
                sessionOptions.AddExtraParam("payment_method_options[pix][mandate_options][payment_schedule]", "monthly");
                sessionOptions.AddExtraParam("payment_method_options[pix][mandate_options][reference]", "ServiceApp Receptionist " + plan.Id);
                sessionOptions.AddExtraParam("payment_method_options[pix][mandate_options][start_date]", DateTime.UtcNow.AddDays(4).ToString("yyyy-MM-dd"));

                var session = new SessionService().Create(sessionOptions);
                tenant.Country = "BR";
                tenant.Region = plan.Region;
                ReceptionistStore.Instance.SaveTenant(tenant);
                var checkoutUrl = session.RawJObject != null && session.RawJObject["url"] != null
                    ? session.RawJObject["url"].ToString()
                    : ("https://checkout.stripe.com/pay/" + session.Id);
                return Ok(new
                {
                    url = checkoutUrl,
                    paymentMethod = "pix_automatico",
                    plan = plan.Id,
                    currency = "BRL",
                    amount = plan.Amount,
                    subscriptionBilling = "monthly"
                });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "CreatePixAutomaticoCheckout failed.");
                return Content(HttpStatusCode.BadGateway, new { error = "Unable to start Pix Automático enrollment. Please try again later." });
            }
        }

        // PIX (Brazil only): a PIX PaymentIntent cannot auto-renew, so this pays
        // for ONE month manually. Card subscription is the auto-renewing route.
        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/pix")]
        public IHttpActionResult CreatePix(string tenantId, [FromBody] ReceptionistPixRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            var plan = ReceptionistStore.FindPlan(req != null ? req.Plan : null, "BR");
            if (plan == null) return BadRequest("Invalid plan.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var customerId = EnsureStripeCustomer(tenant, req != null ? req.PayerEmail : null);
                var piService = new PaymentIntentService();
                var pixOpts = new PaymentIntentCreateOptions
                {
                    Amount = plan.AmountMinor,
                    Currency = "brl",
                    Customer = customerId,
                    PaymentMethodTypes = new List<string> { "pix" },
                    Confirm = true,
                    Metadata = BillingMetadata(tenant, plan, "BR")
                };
                pixOpts.AddExtraParam("payment_method_data[type]", "pix");
                pixOpts.AddExtraParam("payment_method_data[billing_details][name]", req != null && !string.IsNullOrWhiteSpace(req.PayerName) ? req.PayerName : "ServiceApp User");
                if (req != null && !string.IsNullOrWhiteSpace(req.PayerEmail))
                    pixOpts.AddExtraParam("payment_method_data[billing_details][email]", req.PayerEmail);
                if (req != null && !string.IsNullOrWhiteSpace(req.TaxId))
                    pixOpts.AddExtraParam("payment_method_data[billing_details][tax_id]", new string(req.TaxId.Where(char.IsDigit).ToArray()));
                var pi = piService.Create(pixOpts);

                string pixCode = "";
                string qrUrl = null;
                int? expiresAt = null;
                var nextAction = pi.RawJObject != null ? pi.RawJObject["next_action"] as JObject : null;
                var pixDisplay = nextAction != null ? nextAction["pix_display_qr_code"] as JObject : null;
                if (pixDisplay != null)
                {
                    pixCode = (string)pixDisplay["data"] ?? "";
                    qrUrl = (string)pixDisplay["image_url_png"] ?? (string)pixDisplay["image_url_svg"];
                    if (pixDisplay["expires_at"] != null) expiresAt = (int)pixDisplay["expires_at"];
                }
                return Ok(new { paymentIntentId = pi.Id, status = pi.Status, pixCode = pixCode, qrImageUrl = qrUrl, expiresAt = expiresAt });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "CreatePix failed.");
                return Content(HttpStatusCode.BadGateway, new { error = "Unable to create PIX payment. Please try again later." });
            }
        }

        private static void ActivatePlan(ReceptionistTenantRecord tenant, ReceptionistPlanDto plan, DateTime? periodEndUtc, bool resetMinutes, string country = null)
        {
            tenant.PlanId = plan.Id;
            tenant.MinutesLimit = plan.Minutes;
            if (resetMinutes) tenant.MinutesUsed = 0;
            tenant.PaymentFailed = false;
            // Keep the tenant's real ISO country; Region is the pricing region.
            var c = ReceptionistStore.NormalizeCountry(country) ?? ReceptionistStore.NormalizeCountry(plan.Country);
            if (c != null) tenant.Country = c;
            tenant.Region = plan.Region;
            tenant.StripePriceId = plan.StripePriceId;
            if (periodEndUtc.HasValue)
            {
                tenant.PaidUntilUtc = periodEndUtc.Value;
                tenant.CurrentPeriodEndUtc = periodEndUtc.Value;
            }
            ReceptionistStore.Instance.SaveTenant(tenant);
        }

        private static DateTime? UnixToUtc(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            long secs;
            if (!long.TryParse(token.ToString(), out secs) || secs <= 0) return null;
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(secs);
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/verify")]
        public IHttpActionResult VerifyPayment(string tenantId, [FromBody] ReceptionistVerifyPaymentRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            var country = ResolveCountry(tenant, req != null ? req.Country : null);
            var plan = ReceptionistStore.FindPlan(req != null ? req.Plan : null, country);
            if (plan == null) return BadRequest("Invalid plan.");
            var id = req != null ? (req.SubscriptionId ?? req.PaymentIntentId) : null;
            if (string.IsNullOrWhiteSpace(id)) return BadRequest("Missing subscriptionId.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                if (id.StartsWith("sub_"))
                {
                    var sub = new SubscriptionService().Get(id);
                    var metaTenant = sub.Metadata != null && sub.Metadata.ContainsKey("tenant_id") ? sub.Metadata["tenant_id"] : null;
                    var priceId = sub.Items != null && sub.Items.Data != null && sub.Items.Data.Count > 0
                        && sub.Items.Data[0].Price != null ? sub.Items.Data[0].Price.Id : null;
                    var subPlan = ReceptionistStore.FindPlanByPriceId(priceId);
                    if (string.Equals(metaTenant, tenant.TenantId, StringComparison.Ordinal)
                        && subPlan != null && subPlan.Id == plan.Id
                        && (sub.Status == "active" || sub.Status == "trialing"))
                    {
                        tenant.StripeSubscriptionId = sub.Id;
                        tenant.SubscriptionStatus = sub.Status;
                        tenant.CancelAtPeriodEnd = sub.CancelAtPeriodEnd;
                        ActivatePlan(tenant, subPlan, sub.CurrentPeriodEnd, tenant.PaidUntilUtc == null || tenant.PaidUntilUtc.Value.AddMinutes(1) < sub.CurrentPeriodEnd, country);
                        return Ok(new { status = "active", plan = plan.Id });
                    }
                    return Ok(new { status = sub.Status, plan = tenant.PlanId });
                }

                // Legacy one-off PaymentIntent (PIX / old builds).
                var pi = new PaymentIntentService().Get(id);
                var mTenant = pi.Metadata != null && pi.Metadata.ContainsKey("tenant_id") ? pi.Metadata["tenant_id"] : null;
                var mPlan = pi.Metadata != null && pi.Metadata.ContainsKey("plan_id") ? pi.Metadata["plan_id"] : null;
                if (string.Equals(pi.Status, "succeeded", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(mTenant, tenant.TenantId, StringComparison.Ordinal)
                    && string.Equals(mPlan, plan.Id, StringComparison.OrdinalIgnoreCase)
                    && pi.Amount == plan.AmountMinor
                    && string.Equals(pi.Currency, plan.Currency, StringComparison.OrdinalIgnoreCase))
                {
                    var already = string.Equals(tenant.StripeSubscriptionId, pi.Id, StringComparison.Ordinal)
                        && tenant.PaidUntilUtc.HasValue && tenant.PaidUntilUtc.Value > DateTime.UtcNow;
                    tenant.StripeSubscriptionId = pi.Id;
                    ActivatePlan(tenant, plan, already ? tenant.PaidUntilUtc : DateTime.UtcNow.AddMonths(1), !already, country);
                    return Ok(new { status = "active", plan = plan.Id });
                }
                return Ok(new { status = pi.Status, plan = tenant.PlanId });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "VerifyPayment failed.");
                return Content(HttpStatusCode.BadGateway, new { error = ex.Message });
            }
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/cancel")]
        public IHttpActionResult CancelSubscription(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return TenantUnauthorized();
            try
            {
                if (!string.IsNullOrWhiteSpace(tenant.StripeSubscriptionId)
                    && tenant.StripeSubscriptionId.StartsWith("sub_"))
                {
                    // Cancel at period end: access continues until PaidUntilUtc.
                    StripeConfiguration.ApiKey = GetStripeKey();
                    var sub = new SubscriptionService().Update(tenant.StripeSubscriptionId,
                        new SubscriptionUpdateOptions { CancelAtPeriodEnd = true });
                    tenant.CancelAtPeriodEnd = true;
                    tenant.SubscriptionStatus = sub.Status;
                    ReceptionistStore.Instance.SaveTenant(tenant);
                    return Ok(new { cancelled = true, cancelAtPeriodEnd = true, paidUntilUtc = tenant.PaidUntilUtc });
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "CancelSubscription failed.");
                return Content(HttpStatusCode.BadGateway, new { error = ex.Message });
            }
            // Legacy one-off payment: nothing renews, end access now.
            tenant.PlanId = "free";
            tenant.MinutesLimit = 15;
            tenant.PaidUntilUtc = null;
            tenant.CurrentPeriodEndUtc = null;
            tenant.StripeSubscriptionId = null;
            tenant.SubscriptionStatus = "canceled";
            if (tenant.Config != null) tenant.Config.Mode = "manual";
            ReceptionistStore.Instance.SaveTenant(tenant);
            return Ok(new { cancelled = true, cancelAtPeriodEnd = false });
        }

        [HttpPost]
        [AllowAnonymous]
        [Route("api/billing/stripe-webhook")]
        public IHttpActionResult StripeWebhook()
        {
            var secret = ConfigurationManager.AppSettings["Stripe_Webhook_Secret"];
            if (IsPlaceholder(secret))
                secret = Environment.GetEnvironmentVariable("Stripe_Webhook_Secret");
            if (IsPlaceholder(secret))
                secret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET");
            if (IsPlaceholder(secret))
                secret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SIGNING_SECRET");
            // Existing production alias used by the live promotion webhook.
            if (IsPlaceholder(secret))
                secret = Environment.GetEnvironmentVariable("PromotionWebhookSigningSecretLive");
            if (IsPlaceholder(secret))
                return Content(HttpStatusCode.ServiceUnavailable, new { error = "webhook_secret_not_configured" });
            var json = Request.Content.ReadAsStringAsync().Result;
            IEnumerable<string> sigVals;
            var signature = Request.Headers.TryGetValues("Stripe-Signature", out sigVals) ? sigVals.FirstOrDefault() : null;
            try
            {
                var stripeEvent = EventUtility.ConstructEvent(json, signature, secret);
                var obj = JObject.Parse(json)["data"]?["object"] as JObject;
                if (obj == null) return Ok();
                var type = stripeEvent.Type;

                if (type == "invoice.paid" || type == "invoice.payment_failed")
                    HandleInvoiceEvent(type, obj);
                else if (type == "customer.subscription.updated" || type == "customer.subscription.deleted")
                    HandleSubscriptionEvent(type, obj);
                else if (type == Events.PaymentIntentSucceeded || type == Events.PaymentIntentPaymentFailed)
                    HandlePaymentIntentEvent(type, obj);
                return Ok();
            }
            catch (StripeException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        private static ReceptionistTenantRecord TenantFromStripeObject(JObject obj)
        {
            var meta = obj["metadata"] as JObject;
            var tenantId = meta != null ? (string)meta["tenant_id"] : null;
            if (!string.IsNullOrWhiteSpace(tenantId))
            {
                var byMeta = ReceptionistStore.Instance.GetTenant(tenantId);
                if (byMeta != null) return byMeta;
            }
            var subId = (string)obj["subscription"] ?? (obj["object"] != null && (string)obj["object"] == "subscription" ? (string)obj["id"] : null);
            var bySub = ReceptionistStore.Instance.FindTenantByStripeSubscriptionId(subId);
            if (bySub != null) return bySub;
            return ReceptionistStore.Instance.FindTenantByStripeCustomerId((string)obj["customer"]);
        }

        private static ReceptionistPlanDto PlanFromInvoice(JObject invoice)
        {
            var lines = invoice["lines"]?["data"] as JArray;
            if (lines != null)
                foreach (var line in lines)
                {
                    var priceId = (string)line["price"]?["id"] ?? (string)line["pricing"]?["price_details"]?["price"];
                    var plan = ReceptionistStore.FindPlanByPriceId(priceId);
                    if (plan != null) return plan;
                }
            return null;
        }

        private void HandleInvoiceEvent(string type, JObject invoice)
        {
            var tenant = TenantFromStripeObject(invoice);
            var plan = PlanFromInvoice(invoice);
            if (tenant == null || plan == null) return;
            var currency = (string)invoice["currency"];
            if (!string.Equals(currency, plan.Currency, StringComparison.OrdinalIgnoreCase)) return;

            if (type == "invoice.paid")
            {
                // Signed webhook + matching line price is the proof of payment.
                // Do not require amount_paid >= full price: a prorated plan
                // change legitimately pays less than the new plan's price.
                var amountPaid = invoice["amount_paid"] != null ? (long)invoice["amount_paid"] : 0;
                if (amountPaid < 0) return;
                var lines = invoice["lines"]?["data"] as JArray;
                DateTime? periodEnd = null;
                if (lines != null && lines.Count > 0) periodEnd = UnixToUtc(lines[0]["period"]?["end"]);
                if (!periodEnd.HasValue) periodEnd = DateTime.UtcNow.AddMonths(1);
                // Idempotent: replaying the same invoice must not reset minutes again.
                var isNewPeriod = !tenant.PaidUntilUtc.HasValue || periodEnd.Value > tenant.PaidUntilUtc.Value.AddMinutes(1);
                tenant.StripeSubscriptionId = (string)invoice["subscription"] ?? tenant.StripeSubscriptionId;
                tenant.SubscriptionStatus = "active";
                var invMeta = invoice["metadata"] as JObject;
                ActivatePlan(tenant, plan, periodEnd, isNewPeriod,
                    invMeta != null ? (string)invMeta["country"] : tenant.Country);
            }
            else
            {
                // Renewal failed: keep access until the paid period ends, then gate.
                tenant.SubscriptionStatus = "past_due";
                if (!tenant.PaidUntilUtc.HasValue || tenant.PaidUntilUtc.Value <= DateTime.UtcNow)
                {
                    tenant.PaymentFailed = true;
                    if (tenant.Config != null) tenant.Config.Mode = "manual";
                }
                ReceptionistStore.Instance.SaveTenant(tenant);
            }
        }

        private void HandleSubscriptionEvent(string type, JObject sub)
        {
            var tenant = TenantFromStripeObject(sub);
            if (tenant == null) return;
            var items = sub["items"]?["data"] as JArray;
            var priceId = items != null && items.Count > 0 ? (string)items[0]["price"]?["id"] : null;
            var plan = ReceptionistStore.FindPlanByPriceId(priceId);
            var status = (string)sub["status"];
            var periodEnd = UnixToUtc(sub["current_period_end"]);
            tenant.StripeSubscriptionId = (string)sub["id"] ?? tenant.StripeSubscriptionId;
            tenant.SubscriptionStatus = status;
            tenant.CancelAtPeriodEnd = sub["cancel_at_period_end"] != null && (bool)sub["cancel_at_period_end"];

            if (type == "customer.subscription.deleted" || status == "canceled" || status == "incomplete_expired" || status == "unpaid")
            {
                tenant.PlanId = "free";
                tenant.MinutesLimit = 15;
                tenant.PaidUntilUtc = null;
                tenant.CurrentPeriodEndUtc = null;
                tenant.PaymentFailed = status == "unpaid";
                if (tenant.Config != null) tenant.Config.Mode = "manual";
                ReceptionistStore.Instance.SaveTenant(tenant);
                return;
            }
            if (plan != null && (status == "active" || status == "trialing"))
            {
                var isNewPeriod = periodEnd.HasValue
                    && (!tenant.PaidUntilUtc.HasValue || periodEnd.Value > tenant.PaidUntilUtc.Value.AddMinutes(1));
                // Reset minutes only when this event opens a new period;
                // invoice.paid for the same period then sees PaidUntilUtc
                // already advanced and does not reset a second time.
                var subMeta = sub["metadata"] as JObject;
                ActivatePlan(tenant, plan, periodEnd, isNewPeriod,
                    subMeta != null ? (string)subMeta["country"] : tenant.Country);
                return;
            }
            // incomplete / past_due: record status; gate applies via PaidUntilUtc/PaymentFailed.
            if (status == "past_due" && (!tenant.PaidUntilUtc.HasValue || tenant.PaidUntilUtc.Value <= DateTime.UtcNow))
            {
                tenant.PaymentFailed = true;
                if (tenant.Config != null) tenant.Config.Mode = "manual";
            }
            ReceptionistStore.Instance.SaveTenant(tenant);
        }

        private void HandlePaymentIntentEvent(string type, JObject pi)
        {
            // Backward compat: PIX and pre-subscription builds (one month, no renewal).
            // Subscription invoice PaymentIntents have no tenant metadata and are
            // handled by invoice.paid instead, so they are ignored here.
            var meta = pi["metadata"] as JObject;
            // Presupuesto document payments (purpose=presupuesto) are
            // confirmed synchronously via /api/Presupuesto/ConfirmPayment
            // and must never touch Receptionist tenant state.
            if (meta != null && string.Equals((string)meta["purpose"], "presupuesto", StringComparison.OrdinalIgnoreCase)) return;
            if (meta == null || meta["tenant_id"] == null || meta["plan_id"] == null) return;
            var tenant = ReceptionistStore.Instance.GetTenant((string)meta["tenant_id"]);
            var country = meta["country"] != null ? (string)meta["country"] : "BR";
            var plan = ReceptionistStore.FindPlan((string)meta["plan_id"], country);
            if (tenant == null || plan == null) return;
            var amount = pi["amount"] != null ? (long)pi["amount"] : 0;
            if (amount != plan.AmountMinor) return;
            if (!string.Equals((string)pi["currency"], plan.Currency, StringComparison.OrdinalIgnoreCase)) return;

            if (type == Events.PaymentIntentSucceeded)
            {
                var already = string.Equals(tenant.StripeSubscriptionId, (string)pi["id"], StringComparison.Ordinal)
                    && tenant.PaidUntilUtc.HasValue && tenant.PaidUntilUtc.Value > DateTime.UtcNow;
                if (already) return;
                tenant.StripeSubscriptionId = (string)pi["id"];
                ActivatePlan(tenant, plan, DateTime.UtcNow.AddMonths(1), true, country);
            }
            else
            {
                tenant.PaymentFailed = true;
                if (tenant.Config != null) tenant.Config.Mode = "manual";
                ReceptionistStore.Instance.SaveTenant(tenant);
            }
        }


        // =========================================================================
        // 5. Twilio Incoming Voice Webhook -> Gemini 4 Live Media Stream
        // =========================================================================

        // Twilio request signature (X-Twilio-Signature): HMAC-SHA1 with the
        // account auth token over URL + sorted POST params. Fail closed when
        // the token is missing: an unauthenticated public webhook must never
        // be allowed to initiate calls or open a Gemini media stream. Local
        // development must use a configured Twilio test token or a mocked
        // webhook rather than bypassing signature verification.
        // Candidate URLs cover TLS termination at the load balancer.
        private bool IsTwilioSignatureValid()
        {
            var authToken = Environment.GetEnvironmentVariable("Integrations__Twilio__AuthToken");
            if (IsPlaceholder(authToken)) authToken = Environment.GetEnvironmentVariable("TWILIO_AUTH_TOKEN");
            if (IsPlaceholder(authToken)) authToken = ConfigurationManager.AppSettings["TwilioAuthToken"];
            if (IsPlaceholder(authToken))
            {
                Log.Error("Twilio webhook rejected: no Twilio Auth Token is configured.");
                return false;
            }

            string signature = null;
            IEnumerable<string> sigVals;
            if (Request.Headers.TryGetValues("X-Twilio-Signature", out sigVals))
                signature = sigVals.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(signature)) return false;

            var form = HttpContext.Current != null ? HttpContext.Current.Request.Form : null;
            var paramSuffix = new StringBuilder();
            if (form != null)
            {
                foreach (var key in form.AllKeys.Where(k => k != null).OrderBy(k => k, StringComparer.Ordinal))
                    paramSuffix.Append(key).Append(form[key] ?? string.Empty);
            }

            var candidates = new List<string>();
            var uri = Request.RequestUri;
            if (uri != null)
            {
                candidates.Add(uri.AbsoluteUri);
                candidates.Add("https://" + uri.Authority + uri.PathAndQuery);
                candidates.Add("http://" + uri.Authority + uri.PathAndQuery);
            }
            var httpRequest = HttpContext.Current != null ? HttpContext.Current.Request : null;
            if (httpRequest != null && uri != null)
            {
                var forwardedHost = httpRequest.Headers["X-Forwarded-Host"];
                if (!string.IsNullOrWhiteSpace(forwardedHost))
                    candidates.Add("https://" + forwardedHost.Split(',')[0].Trim() + uri.PathAndQuery);

                // Keep HostUrl as an independent candidate. The forwarded
                // host can differ from the URL configured in Twilio.
                var configuredHost = ConfigurationManager.AppSettings["HostUrl"];
                if (IsPlaceholder(configuredHost))
                    configuredHost = Environment.GetEnvironmentVariable("HOST_URL");
                Uri configuredUri;
                if (!IsPlaceholder(configuredHost)
                    && Uri.TryCreate(configuredHost.Trim(), UriKind.Absolute, out configuredUri))
                    candidates.Add("https://" + configuredUri.Authority + uri.PathAndQuery);

                var publicBaseUrl = GetPublicHostBaseUrl();
                if (!string.IsNullOrWhiteSpace(publicBaseUrl))
                    candidates.Add(publicBaseUrl.TrimEnd('/') + uri.PathAndQuery);
            }

            using (var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(authToken.Trim())))
            {
                foreach (var candidate in candidates.Distinct())
                {
                    var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(candidate + paramSuffix));
                    if (FixedTimeEquals(Convert.ToBase64String(hash), signature.Trim()))
                        return true;
                }
            }
            return false;
        }

        [HttpPost]
        [HttpGet]
        [Route("api/receptionist/twilio/voice")]
        public HttpResponseMessage TwilioIncomingVoice()
        {
            if (!IsTwilioSignatureValid())
            {
                var forbidden = XmlResponse("<?xml version=\"1.0\" encoding=\"UTF-8\"?><Response><Hangup/></Response>");
                forbidden.StatusCode = HttpStatusCode.Forbidden;
                return forbidden;
            }

            var form = HttpContext.Current != null ? HttpContext.Current.Request.Form : null;
            var query = HttpContext.Current != null ? HttpContext.Current.Request.QueryString : null;

            var toNumber = (form != null ? form["To"] : null) ?? (query != null ? query["To"] : null);
            var forwardedFrom = (form != null ? form["ForwardedFrom"] : null) ?? (query != null ? query["ForwardedFrom"] : null);
            var fromNumber = (form != null ? form["From"] : null) ?? (query != null ? query["From"] : null) ?? "";
            var callSid = (form != null ? form["CallSid"] : null) ?? (query != null ? query["CallSid"] : null) ?? Guid.NewGuid().ToString("D");
            var explicitTenantId = query != null ? query["tenantId"] : null;

            // The Twilio destination (To) is shared by tenants and must never
            // be used to guess an account. Resolve forwarded calls only by the
            // original business number supplied by Twilio, or an explicit tenant id.
            var tenant = !string.IsNullOrWhiteSpace(explicitTenantId)
                ? ReceptionistStore.Instance.GetTenant(explicitTenantId)
                : ReceptionistStore.Instance.FindTenantByPhoneNumber(forwardedFrom);

            if (tenant == null)
            {
                Log.Warn("Twilio incoming call rejected: no unique tenant matched ForwardedFrom.");
                return XmlResponse("<?xml version=\"1.0\" encoding=\"UTF-8\"?><Response><Hangup/></Response>");
            }

            // Paid gate + manual mode: AI answers only in Auto/Auto Calendar with a paid subscription.
            var aiAllowed = HasPaidSubscription(tenant) && tenant.Config != null &&
                !string.Equals(tenant.Config.Mode, "manual", StringComparison.OrdinalIgnoreCase);
            if (!aiAllowed)
            {
                if (tenant.Config != null && !string.IsNullOrWhiteSpace(tenant.Config.TransferNumber))
                {
                    var dialTwiml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Response><Dial>"
                        + SecurityElement.Escape(tenant.Config.TransferNumber)
                        + "</Dial></Response>";
                    return XmlResponse(dialTwiml);
                }
                return XmlResponse("<?xml version=\"1.0\" encoding=\"UTF-8\"?><Response><Hangup/></Response>");
            }

            var publicBaseUrl = GetPublicHostBaseUrl();
            var publicUri = new Uri(publicBaseUrl);
            // Twilio Media Streams requires secure WebSockets (wss://).
            var streamUrl = "wss://" + publicUri.Authority + "/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx";

            var twiml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
                + "<Response>"
                + "<Connect>"
                + "<Stream url=\"" + SecurityElement.Escape(streamUrl) + "\">"
                + "<Parameter name=\"tenantId\" value=\"" + SecurityElement.Escape(tenant.TenantId) + "\" />"
                + "<Parameter name=\"callerPhone\" value=\"" + SecurityElement.Escape(fromNumber) + "\" />"
                + "<Parameter name=\"callSid\" value=\"" + SecurityElement.Escape(callSid) + "\" />"
                + "</Stream>"
                + "</Connect>"
                + "</Response>";

            return XmlResponse(twiml);
        }

        // =========================================================================
        // Helpers
        // =========================================================================

        private static HttpResponseMessage XmlResponse(string xml)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            };
        }

        private static string EnsureStripeCustomer(ReceptionistTenantRecord tenant, string email)
        {
            if (!string.IsNullOrWhiteSpace(tenant.StripeCustomerId))
            {
                try
                {
                    var existing = new CustomerService().Get(tenant.StripeCustomerId);
                    var deleted = existing.RawJObject != null && existing.RawJObject["deleted"] != null
                        && (bool)existing.RawJObject["deleted"];
                    if (!deleted) return tenant.StripeCustomerId;
                }
                catch { /* stale/deleted customer: fall through and recreate */ }
                tenant.StripeCustomerId = null;
            }

            var cs = new CustomerService();
            var customer = cs.Create(new CustomerCreateOptions
            {
                Email = email,
                Metadata = new Dictionary<string, string> { { "tenant_id", tenant.TenantId } }
            });
            tenant.StripeCustomerId = customer.Id;
            ReceptionistStore.Instance.SaveTenant(tenant);
            return customer.Id;
        }

        private static ReceptionistTenantInfoDto BuildTenantInfo(ReceptionistTenantRecord t, bool includeApiKey)
        {
            var number = string.IsNullOrWhiteSpace(t.TwilioNumber)
                ? ReceptionistStore.DefaultTwilioNumber()
                : t.TwilioNumber;

            return new ReceptionistTenantInfoDto
            {
                Id = t.TenantId,
                ApiKey = includeApiKey ? t.ApiKey : null,
                Config = t.Config ?? ReceptionistConfigDto.CreateDefault(),
                Phones = new List<ReceptionistPhoneDto>
                {
                    new ReceptionistPhoneDto
                    {
                        Id = "phone-primary",
                        PhoneNumber = number,
                        Country = number.StartsWith("+55") ? "BR" : (number.StartsWith("+48") ? "PL" : "US"),
                        Status = "active"
                    }
                }
            };
        }
    }
}
