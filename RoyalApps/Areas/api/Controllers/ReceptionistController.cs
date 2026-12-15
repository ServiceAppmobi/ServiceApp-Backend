using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security;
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
            return ConfigurationManager.AppSettings["Stripe_Account"]
                ?? Environment.GetEnvironmentVariable("Stripe_Account")
                ?? string.Empty;
        }

        private static bool HasPaidSubscription(ReceptionistTenantRecord tenant)
        {
            if (tenant == null || string.IsNullOrWhiteSpace(tenant.PlanId)) return false;
            if (string.Equals(tenant.PlanId, "free", StringComparison.OrdinalIgnoreCase)) return false;
            if (tenant.PaymentFailed) return false;
            // Legacy paid tenants have no PaidUntilUtc yet; new payments set it (+1 month).
            if (tenant.PaidUntilUtc.HasValue && tenant.PaidUntilUtc.Value <= DateTime.UtcNow) return false;
            return tenant.MinutesUsed < tenant.MinutesLimit;
        }

        private bool IsAppApiKeyValid()
        {
            var expected = ConfigurationManager.AppSettings["Api-Key"];
            if (string.IsNullOrWhiteSpace(expected)) return true;
            IEnumerable<string> vals;
            if (Request.Headers.TryGetValues("Api-Key", out vals))
            {
                var first = vals.FirstOrDefault();
                if (string.Equals(first, expected, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private ReceptionistTenantRecord AuthorizeTenant(string tenantId)
        {
            var tenant = ReceptionistStore.Instance.GetTenant(tenantId);
            if (tenant == null) return null;

            IEnumerable<string> vals;
            if (Request.Headers.TryGetValues("x-api-key", out vals))
            {
                var provided = vals.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(provided) && string.Equals(provided, tenant.ApiKey, StringComparison.Ordinal))
                {
                    return tenant;
                }
            }

            if (IsAppApiKeyValid())
            {
                return tenant;
            }

            return null;
        }

        private string GetPublicHostBaseUrl()
        {
            if (Request != null && Request.RequestUri != null)
            {
                var scheme = "https";
                if (Request.RequestUri.IsLoopback) scheme = Request.RequestUri.Scheme;
                return scheme + "://" + Request.RequestUri.Authority;
            }
            var host = ConfigurationManager.AppSettings["HostUrl"] ?? "https://api-mobile-eu.propertiesplatform.com";
            return host.TrimEnd('/');
        }

        // =========================================================================
        // 1. Tenant Provisioning & Config (iOS & Android)
        // =========================================================================

        [HttpPost]
        [Route("api/tenants/provision")]
        public IHttpActionResult ProvisionTenant([FromBody] ReceptionistProvisionRequest req)
        {
            if (!IsAppApiKeyValid())
                return Unauthorized();

            var ownerId = req != null && !string.IsNullOrWhiteSpace(req.UserId)
                ? req.UserId.Trim()
                : (User != null && User.Identity != null && User.Identity.IsAuthenticated ? User.Identity.Name : null);

            var tenant = ReceptionistStore.Instance.ProvisionOrGetByOwner(
                ownerId,
                req != null ? req.BusinessName : null,
                req != null ? req.OwnerName : null,
                req != null ? req.Phone : null,
                req != null ? req.Language : null);

            return Ok(BuildTenantInfo(tenant, true));
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}")]
        public IHttpActionResult GetTenant(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
            return Ok(BuildTenantInfo(tenant, false));
        }

        [HttpPut]
        [Route("api/tenants/{tenantId}/config")]
        public IHttpActionResult SaveConfig(string tenantId, [FromBody] ReceptionistConfigDto config)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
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
            if (tenant == null) return Unauthorized();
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
            if (tenant == null) return Unauthorized();
            return Ok(ReceptionistStore.CuratedVoices);
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/live-token")]
        public async Task<IHttpActionResult> CreateLiveToken(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();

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
                : (tenant.Config != null ? tenant.Config.GreetingText : "Hello, thank you for calling ServiceApp. How can I help you today?");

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
            if (tenant == null) return Unauthorized();
            return Ok(ReceptionistStore.Instance.ListCalls(tenant.TenantId));
        }

        [HttpPatch]
        [Route("api/tenants/{tenantId}/calls/{callId}")]
        public IHttpActionResult UpdateCallStatus(string tenantId, string callId, [FromBody] ReceptionistUpdateCallStatusRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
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
            if (tenant == null) return Unauthorized();
            return Ok(ReceptionistStore.Instance.ListBookings(tenant.TenantId));
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}/forwarding")]
        public IHttpActionResult GetForwarding(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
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
            if (tenant == null) return Unauthorized();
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
            if (tenant == null) return Unauthorized();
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
        public IHttpActionResult ListPlans()
        {
            return Ok(ReceptionistStore.Plans);
        }

        [HttpGet]
        [Route("api/tenants/{tenantId}/billing/usage")]
        public IHttpActionResult GetUsage(string tenantId)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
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
                PaymentFailed = tenant.PaymentFailed
            });
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/subscribe-native")]
        public IHttpActionResult SubscribeNative(string tenantId, [FromBody] ReceptionistCheckoutRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
            var plan = FindPlan(req != null ? req.Plan : null);
            if (plan == null) return BadRequest("Invalid plan.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var customerId = EnsureStripeCustomer(tenant, req != null ? req.Email : null);

                var ekService = new EphemeralKeyService();
                var ek = ekService.Create(new EphemeralKeyCreateOptions
                {
                    Customer = customerId,
                    StripeVersion = "2020-08-27"
                });
                var ekSecret = ek.RawJObject != null && ek.RawJObject["secret"] != null
                    ? ek.RawJObject["secret"].ToString()
                    : null;

                var piService = new PaymentIntentService();
                var pi = piService.Create(new PaymentIntentCreateOptions
                {
                    Amount = plan.PriceBrl * 100L,
                    Currency = "brl",
                    Customer = customerId,
                    PaymentMethodTypes = new List<string> { "card" },
                    Metadata = new Dictionary<string, string>
                    {
                        { "tenant_id", tenant.TenantId },
                        { "plan_id", plan.Id },
                        { "product", "ai_receptionist" }
                    }
                });

                return Ok(new
                {
                    customerId = customerId,
                    ephemeralKeySecret = ekSecret,
                    paymentIntentClientSecret = pi.ClientSecret,
                    subscriptionId = pi.Id
                });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "SubscribeNative failed.");
                return Content(HttpStatusCode.BadGateway, new { error = ex.Message });
            }
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/checkout")]
        public IHttpActionResult CreateCheckout(string tenantId, [FromBody] ReceptionistCheckoutRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
            var plan = FindPlan(req != null ? req.Plan : null);
            if (plan == null) return BadRequest("Invalid plan.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var customerId = EnsureStripeCustomer(tenant, req != null ? req.Email : null);
                var sessionService = new SessionService();
                var session = sessionService.Create(new SessionCreateOptions
                {
                    Customer = customerId,
                    Mode = "payment",
                    Metadata = new Dictionary<string, string>
                    {
                        { "tenant_id", tenant.TenantId },
                        { "plan_id", plan.Id },
                        { "product", "ai_receptionist" }
                    },
                    PaymentIntentData = new SessionPaymentIntentDataOptions
                    {
                        Metadata = new Dictionary<string, string>
                        {
                            { "tenant_id", tenant.TenantId },
                            { "plan_id", plan.Id },
                            { "product", "ai_receptionist" }
                        }
                    },
                    SuccessUrl = "serviceapp://billing-success?plan=" + Uri.EscapeDataString(plan.Id),
                    CancelUrl = "serviceapp://receptionist",
                    LineItems = new List<SessionLineItemOptions>
                    {
                        new SessionLineItemOptions
                        {
                            Quantity = 1,
                            PriceData = new SessionLineItemPriceDataOptions
                            {
                                Currency = "brl",
                                UnitAmount = plan.PriceBrl * 100L,
                                ProductData = new SessionLineItemPriceDataProductDataOptions
                                {
                                    Name = "ServiceApp AI Receptionist — " + plan.Name
                                }
                            }
                        }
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

        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/pix")]
        public IHttpActionResult CreatePix(string tenantId, [FromBody] ReceptionistPixRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
            var plan = FindPlan(req != null ? req.Plan : null);
            if (plan == null) return BadRequest("Invalid plan.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var customerId = EnsureStripeCustomer(tenant, req != null ? req.PayerEmail : null);
                var piService = new PaymentIntentService();
                var pixOpts = new PaymentIntentCreateOptions
                {
                    Amount = plan.PriceBrl * 100L,
                    Currency = "brl",
                    Customer = customerId,
                    PaymentMethodTypes = new List<string> { "pix" },
                    Confirm = true,
                    Metadata = new Dictionary<string, string>
                    {
                        { "tenant_id", tenant.TenantId },
                        { "plan_id", plan.Id },
                        { "product", "ai_receptionist" },
                        { "tax_id", req != null ? (req.TaxId ?? "") : "" }
                    }
                };
                pixOpts.AddExtraParam("payment_method_data[type]", "pix");
                pixOpts.AddExtraParam("payment_method_data[billing_details][name]", req != null && !string.IsNullOrWhiteSpace(req.PayerName) ? req.PayerName : "ServiceApp User");
                if (req != null && !string.IsNullOrWhiteSpace(req.PayerEmail))
                {
                    pixOpts.AddExtraParam("payment_method_data[billing_details][email]", req.PayerEmail);
                }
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

                return Ok(new
                {
                    paymentIntentId = pi.Id,
                    status = pi.Status,
                    pixCode = pixCode,
                    qrImageUrl = qrUrl,
                    expiresAt = expiresAt
                });
            }
            catch (Exception ex)
            {
                Log.Error(ex, "CreatePix failed.");
                return Content(HttpStatusCode.BadGateway, new { error = ex.Message, message = ex.Message });
            }
        }

        [HttpPost]
        [Route("api/tenants/{tenantId}/billing/verify")]
        public IHttpActionResult VerifyPayment(string tenantId, [FromBody] ReceptionistVerifyPaymentRequest req)
        {
            var tenant = AuthorizeTenant(tenantId);
            if (tenant == null) return Unauthorized();
            var plan = FindPlan(req != null ? req.Plan : null);
            if (plan == null) return BadRequest("Invalid plan.");

            var piId = req != null ? (req.PaymentIntentId ?? req.SubscriptionId) : null;
            if (string.IsNullOrWhiteSpace(piId)) return BadRequest("Missing paymentIntentId.");

            try
            {
                StripeConfiguration.ApiKey = GetStripeKey();
                var piService = new PaymentIntentService();
                var pi = piService.Get(piId);
                var metaTenant = pi.Metadata != null && pi.Metadata.ContainsKey("tenant_id") ? pi.Metadata["tenant_id"] : null;
                var metaPlan = pi.Metadata != null && pi.Metadata.ContainsKey("plan_id") ? pi.Metadata["plan_id"] : null;
                var metaProduct = pi.Metadata != null && pi.Metadata.ContainsKey("product") ? pi.Metadata["product"] : null;
                if (string.Equals(pi.Status, "succeeded", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(metaTenant, tenant.TenantId, StringComparison.Ordinal)
                    && string.Equals(metaPlan, plan.Id, StringComparison.OrdinalIgnoreCase)
                    && (metaProduct == null || string.Equals(metaProduct, "ai_receptionist", StringComparison.OrdinalIgnoreCase))
                    && pi.Amount == plan.PriceBrl * 100L
                    && string.Equals(pi.Currency, "brl", StringComparison.OrdinalIgnoreCase))
                {
                    tenant.PlanId = plan.Id;
                    tenant.MinutesLimit = plan.Minutes;
                    tenant.MinutesUsed = 0;
                    tenant.PaymentFailed = false;
                    tenant.PaidUntilUtc = DateTime.UtcNow.AddMonths(1);
                    tenant.StripeSubscriptionId = pi.Id;
                    ReceptionistStore.Instance.SaveTenant(tenant);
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
            if (tenant == null) return Unauthorized();
            tenant.PlanId = "free";
            tenant.MinutesLimit = 15;
            tenant.PaidUntilUtc = null;
            tenant.StripeSubscriptionId = null;
            if (tenant.Config != null) tenant.Config.Mode = "manual";
            ReceptionistStore.Instance.SaveTenant(tenant);
            return Ok(new { cancelled = true });
        }


        [HttpPost]
        [AllowAnonymous]
        [Route("api/billing/stripe-webhook")]
        public IHttpActionResult StripeWebhook()
        {
            var secret = ConfigurationManager.AppSettings["Stripe_Webhook_Secret"];
            if (string.IsNullOrWhiteSpace(secret) || secret.StartsWith("__"))
                return Content(HttpStatusCode.ServiceUnavailable, new { error = "webhook_secret_not_configured" });
            var json = Request.Content.ReadAsStringAsync().Result;
            IEnumerable<string> sigVals;
            var signature = Request.Headers.TryGetValues("Stripe-Signature", out sigVals) ? sigVals.FirstOrDefault() : null;
            try
            {
                var stripeEvent = EventUtility.ConstructEvent(json, signature, secret);
                var pi = stripeEvent.Data.Object as PaymentIntent;
                if (pi != null && pi.Metadata != null && pi.Metadata.ContainsKey("tenant_id")
                    && pi.Metadata.ContainsKey("plan_id"))
                {
                    var tenant = ReceptionistStore.Instance.GetTenant(pi.Metadata["tenant_id"]);
                    var plan = FindPlan(pi.Metadata["plan_id"]);
                    if (tenant != null && plan != null && pi.Amount == plan.PriceBrl * 100L)
                    {
                        if (stripeEvent.Type == Events.PaymentIntentSucceeded)
                        {
                            tenant.PlanId = plan.Id;
                            tenant.MinutesLimit = plan.Minutes;
                            tenant.MinutesUsed = 0;
                            tenant.PaymentFailed = false;
                            tenant.PaidUntilUtc = DateTime.UtcNow.AddMonths(1);
                            tenant.StripeSubscriptionId = pi.Id;
                            ReceptionistStore.Instance.SaveTenant(tenant);
                        }
                        else if (stripeEvent.Type == Events.PaymentIntentPaymentFailed)
                        {
                            tenant.PaymentFailed = true;
                            if (tenant.Config != null) tenant.Config.Mode = "manual";
                            ReceptionistStore.Instance.SaveTenant(tenant);
                        }
                    }
                }
                return Ok();
            }
            catch (StripeException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // =========================================================================
        // 5. Twilio Incoming Voice Webhook -> Gemini 4 Live Media Stream
        // =========================================================================

        [HttpPost]
        [HttpGet]
        [Route("api/receptionist/twilio/voice")]
        public HttpResponseMessage TwilioIncomingVoice()
        {
            var form = HttpContext.Current != null ? HttpContext.Current.Request.Form : null;
            var query = HttpContext.Current != null ? HttpContext.Current.Request.QueryString : null;

            var toNumber = (form != null ? form["To"] : null) ?? (query != null ? query["To"] : null);
            var forwardedFrom = (form != null ? form["ForwardedFrom"] : null) ?? (query != null ? query["ForwardedFrom"] : null);
            var fromNumber = (form != null ? form["From"] : null) ?? (query != null ? query["From"] : null) ?? "";
            var callSid = (form != null ? form["CallSid"] : null) ?? (query != null ? query["CallSid"] : null) ?? Guid.NewGuid().ToString("D");
            var explicitTenantId = query != null ? query["tenantId"] : null;

            var tenant = !string.IsNullOrWhiteSpace(explicitTenantId)
                ? ReceptionistStore.Instance.GetTenant(explicitTenantId)
                : (ReceptionistStore.Instance.FindTenantByPhoneNumber(forwardedFrom)
                   ?? ReceptionistStore.Instance.FindTenantByPhoneNumber(toNumber));

            if (tenant == null)
            {
                tenant = ReceptionistStore.Instance.ProvisionOrGetByOwner("default-twilio", "ServiceApp", "", toNumber, "pt-BR");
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

            var host = Request.RequestUri.Authority;
            var wsScheme = Request.RequestUri.IsLoopback ? "ws" : "wss";
            var streamUrl = wsScheme + "://" + host + "/Areas/api/Receptionist/TwilioMediaStreamHandler.ashx";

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

        private static ReceptionistPlanDto FindPlan(string planId)
        {
            if (string.IsNullOrWhiteSpace(planId)) return null;
            return ReceptionistStore.Plans.FirstOrDefault(p => string.Equals(p.Id, planId.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static string EnsureStripeCustomer(ReceptionistTenantRecord tenant, string email)
        {
            if (!string.IsNullOrWhiteSpace(tenant.StripeCustomerId))
                return tenant.StripeCustomerId;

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
