using CommonHelper = RoyalApps.Areas.api.Helpers.CommonHelper;
using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Areas.API.Repostories;
using System;
using System.Linq;
using System.Web.Http;
using RoyalApps.Helpers;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Filters;
using System.Net;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Newtonsoft.Json;
using RoyalApps.Areas.api.Repositories;
using RoyalApps.Areas.api.Receptionist;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.api.Repositories.PaymentRepository;
using RoyalApps.Areas.api.Models.AccountModel;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// Presupuesto + Garantía + Manual de Uso document payment
    /// (the wizard previously simulated payment in the apps).
    /// Service providers only, mirroring the app menu gating and
    /// ProviderController.AcceptanceCheckout. The apps pay with
    /// Stripe PaymentSheet; no raw card data reaches this server.
    /// Document generation/sending stays in the apps: ConfirmPayment
    /// returns paid=true plus the entitlement only after Stripe
    /// confirms the PaymentIntent succeeded for this provider at the
    /// server price.
    /// </summary>
    public class PresupuestoController : ApiControllerBase
    {
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IPaymentRepository paymentRepository;

        public PresupuestoController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository,
            IPaymentRepository paymentRepository)
            : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.paymentRepository = paymentRepository;
        }

        /// <summary>
        /// Create a Stripe card PaymentIntent for a Presupuesto plan.
        /// Body: { plan: "INICIO"|"COMPLETO", documentCount?, country?,
        /// companyEmail, clientEmail, documentNumber?, trade? }.
        /// The amount/currency come from the server price catalogue or
        /// the matching docs.serviceapp.mobi Stripe Price, never from
        /// the client. Returns the PaymentSheet fields:
        /// { clientSecret, paymentIntentId, customerId,
        ///   ephemeralKeySecret, publishableKey, amountMinor, currency,
        ///   plan, documentCount, countryCode, productId, priceId }.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Presupuesto/CreatePaymentIntent")]
        public IHttpActionResult CreatePaymentIntent(PresupuestoCreatePaymentIntentRequest request)
        {
            if (request == null)
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "Request body is required."));

            var plan = FirstNonEmpty(request.Plan, request.Tier);
            var country = FirstNonEmpty(request.CountryCode, request.Country);
            var companyEmail = TrimOrEmpty(request.CompanyEmail);
            var clientEmail = TrimOrEmpty(request.ClientEmail);
            if (!IsEmail(companyEmail) || !IsEmail(clientEmail))
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid",
                    "Valid companyEmail and clientEmail are required."));

            try
            {
                Aspnetuserdetails userDetail;
                Guid providerId;
                if (!TryGetProvider(out userDetail, out providerId))
                    return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "Provider account not found."));

                var price = paymentRepository.GetPresupuestoPrice(plan, request.DocumentCount, country);
                if (price == null)
                    return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid",
                        "Unknown Presupuesto plan. Use INICIO (1 document) or COMPLETO (3 documents)."));

                var customerId = paymentRepository.EnsureStripeCustomer(userDetail);
                if (string.IsNullOrWhiteSpace(customerId))
                    return Content(HttpStatusCode.BadGateway,
                        PresupuestoError("error", "Could not create a Stripe customer for this account."));

                var data = paymentRepository.CreatePresupuestoPaymentIntent(
                    customerId, providerId, price, companyEmail, clientEmail,
                    TrimOrEmpty(request.DocumentNumber), TrimOrEmpty(request.Trade));
                if (data == null || data.PaymentIntent == null)
                    return Content(HttpStatusCode.BadGateway,
                        PresupuestoError("error", "Unable to create the Presupuesto payment."));

                string ephemeralKeySecret = string.Empty;
                try
                {
                    var ephemeralKey = paymentRepository.GetEphemeralKey(customerId);
                    ephemeralKeySecret = ephemeralKey != null && ephemeralKey.data != null
                        ? ephemeralKey.data.ToString() : string.Empty;
                }
                catch (Exception)
                {
                    // PaymentSheet still works with the client secret alone.
                    ephemeralKeySecret = string.Empty;
                }

                var paymentIntent = data.PaymentIntent;
                return Ok(new
                {
                    status = "pending_payment",
                    paid = false,
                    clientSecret = paymentIntent.ClientSecret,
                    paymentIntentId = paymentIntent.Id,
                    customerId = customerId,
                    ephemeralKeySecret = ephemeralKeySecret,
                    customer = new { id = customerId, ephemeralKeySecret = ephemeralKeySecret },
                    publishableKey = CommonHelper.GetStripePublishableKey(),
                    amountMinor = price.AmountMinor,
                    amountCents = price.AmountMinor,
                    currency = price.Currency,
                    plan = price.Plan,
                    documentCount = price.DocumentCount,
                    countryCode = price.CountryCode,
                    productId = price.ProductId,
                    priceId = price.PriceId
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.BadGateway, PresupuestoError("error", PresupuestoExceptionMessage(ex)));
            }
        }

        /// <summary>
        /// Confirm a Presupuesto payment after PaymentSheet completes.
        /// Body: { paymentIntentId, plan?, documentCount?, country?,
        /// companyEmail?, clientEmail?, documentNumber? }.
        /// Only a succeeded PaymentIntent bound by metadata to this
        /// provider, at the server price, returns 200 paid=true with
        /// the entitlement the apps use to release/send the document.
        /// Idempotent: confirming the same paid intent again returns
        /// the same paid entitlement. A not-yet-paid intent returns
        /// 402 paid=false, because the apps treat 2xx as paid.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Presupuesto/ConfirmPayment")]
        public IHttpActionResult ConfirmPayment(PresupuestoConfirmPaymentRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.PaymentIntentId))
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "paymentIntentId is required."));

            try
            {
                Aspnetuserdetails userDetail;
                Guid providerId;
                if (!TryGetProvider(out userDetail, out providerId))
                    return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "Provider account not found."));

                var verify = paymentRepository.VerifyPresupuestoPayment(
                    request.PaymentIntentId.Trim(), userDetail.StripeCustomerId, providerId);

                if (verify != null && verify.Outcome == "paid" && verify.Price != null)
                {
                    // When the apps echo the plan, it must be the plan
                    // that was actually paid for.
                    var requestedPlan = FirstNonEmpty(request.Plan, request.Tier);
                    if (!string.IsNullOrWhiteSpace(requestedPlan)
                        || request.DocumentCount.HasValue)
                    {
                        var expected = paymentRepository.GetPresupuestoPrice(
                            requestedPlan, request.DocumentCount,
                            FirstNonEmpty(request.CountryCode, request.Country));
                        if (expected == null
                            || !string.Equals(expected.Plan, verify.Price.Plan, StringComparison.OrdinalIgnoreCase)
                            || expected.DocumentCount != verify.Price.DocumentCount)
                        {
                            return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid",
                                "The paid Presupuesto plan does not match the requested plan."));
                        }
                    }

                    return Ok(new
                    {
                        status = "paid",
                        paid = true,
                        paymentIntentId = verify.PaymentIntentId,
                        plan = verify.Price.Plan,
                        documentCount = verify.Price.DocumentCount,
                        countryCode = verify.Price.CountryCode,
                        amountMinor = verify.Price.AmountMinor,
                        currency = verify.Price.Currency,
                        productId = verify.Price.ProductId,
                        priceId = verify.Price.PriceId,
                        companyEmail = verify.CompanyEmail,
                        clientEmail = verify.ClientEmail,
                        documentNumber = verify.DocumentNumber,
                        // The apps release the client-generated document
                        // on this entitlement; the PaymentIntent id is
                        // its stable, re-verifiable token.
                        entitlementToken = verify.PaymentIntentId,
                        entitlement = new
                        {
                            paymentIntentId = verify.PaymentIntentId,
                            providerId = providerId,
                            plan = verify.Price.Plan,
                            documentCount = verify.Price.DocumentCount,
                            companyEmail = verify.CompanyEmail,
                            clientEmail = verify.ClientEmail,
                            documentNumber = verify.DocumentNumber
                        }
                    });
                }

                if (verify != null && verify.Outcome == "pending")
                {
                    return Content((HttpStatusCode)402, new
                    {
                        status = "pending",
                        paid = false,
                        paymentIntentId = request.PaymentIntentId.Trim(),
                        paymentIntentStatus = verify.PaymentIntentStatus,
                        message = !string.IsNullOrWhiteSpace(verify.Message)
                            ? verify.Message : "Payment not completed yet."
                    });
                }

                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid",
                    verify != null && !string.IsNullOrWhiteSpace(verify.Message)
                        ? verify.Message : "The Presupuesto payment could not be verified."));
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.BadGateway, PresupuestoError("error", PresupuestoExceptionMessage(ex)));
            }
        }

        /// <summary>
        /// Cancel a not-yet-paid Presupuesto payment (apps abandoning
        /// PaymentSheet). Body: { paymentIntentId }. A succeeded
        /// intent is reported as paid and is never cancelled/refunded.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Presupuesto/CancelPayment")]
        public IHttpActionResult CancelPayment(PresupuestoConfirmPaymentRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.PaymentIntentId))
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "paymentIntentId is required."));

            try
            {
                Aspnetuserdetails userDetail;
                Guid providerId;
                if (!TryGetProvider(out userDetail, out providerId))
                    return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "Provider account not found."));

                var cancel = paymentRepository.CancelPresupuestoPayment(
                    request.PaymentIntentId.Trim(), userDetail.StripeCustomerId, providerId);

                if (cancel == null || !cancel.Success)
                {
                    var statusCode = cancel != null && cancel.Status == "not_found"
                        ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest;
                    return Content(statusCode, PresupuestoError(
                        cancel != null && !string.IsNullOrWhiteSpace(cancel.Status) ? cancel.Status : "error",
                        cancel != null && !string.IsNullOrWhiteSpace(cancel.Message)
                            ? cancel.Message : "The Presupuesto payment could not be cancelled."));
                }

                return Ok(new
                {
                    status = cancel.Status,
                    paid = cancel.Status == "succeeded",
                    paymentIntentId = request.PaymentIntentId.Trim()
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.BadGateway, PresupuestoError("error", PresupuestoExceptionMessage(ex)));
            }
        }

        /// <summary>
        /// Lists only PDF documents stored in this authenticated Contact's Presupuesto folder.
        /// Other Contact folders and AI Receptionist files are never included.
        /// </summary>
        [HttpGet]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Presupuesto/Documents")]
        public IHttpActionResult GetDocuments()
        {
            Aspnetuserdetails userDetail;
            Guid providerId;
            if (!TryGetProvider(out userDetail, out providerId))
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "Provider account not found."));
            try
            {
                var files = new SharePointContactStorage().ListContactFiles(providerId, "Presupuesto");
                return Ok(new {
                    status = "ok",
                    documents = files.Select(x => new {
                        fileName = x.Name,
                        driveId = x.DriveId,
                        itemId = x.ItemId,
                        webUrl = x.WebUrl,
                        size = x.Size,
                        createdUtc = x.CreatedUtc
                    }).ToList()
                });
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Presupuesto SharePoint document listing failed.");
                return Content(HttpStatusCode.BadGateway, PresupuestoError("storage_error", "Presupuesto documents could not be loaded."));
            }
        }

        /// <summary>
        /// Upload a client-generated Presupuesto PDF after verifying the paid entitlement.
        /// The Contact GUID comes only from the authenticated CRM user, never from the request.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Presupuesto/UploadDocument")]
        public IHttpActionResult UploadDocument(PresupuestoDocumentUploadRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.PaymentIntentId)
                || string.IsNullOrWhiteSpace(request.FileName) || string.IsNullOrWhiteSpace(request.ContentBase64)
                || request.ContentBase64.Length > 6 * 1024 * 1024)
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "paymentIntentId, fileName and contentBase64 are required."));

            Aspnetuserdetails userDetail;
            Guid providerId;
            if (!TryGetProvider(out userDetail, out providerId))
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid", "Provider account not found."));

            try
            {
                var verified = paymentRepository.VerifyPresupuestoPayment(
                    request.PaymentIntentId.Trim(), userDetail.StripeCustomerId, providerId);
                if (verified == null || verified.Outcome != "paid" || verified.Price == null)
                    return Content(HttpStatusCode.PaymentRequired, PresupuestoError("payment_required", "A successful Presupuesto payment is required before upload."));

                var fileName = Path.GetFileName(request.FileName.Trim());
                fileName = Regex.Replace(fileName, @"[^A-Za-z0-9._-]", "_");
                if (String.IsNullOrWhiteSpace(fileName) || fileName.Length > 120
                    || !fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                    return Content(HttpStatusCode.UnsupportedMediaType, PresupuestoError("invalid_file", "Only PDF documents with a supported file name are accepted."));
                var bytes = Convert.FromBase64String(request.ContentBase64);
                if (bytes.Length < 5 || bytes.Length > 4 * 1024 * 1024
                    || Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-")
                    return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid_file", "The upload must be a valid PDF no larger than 4 MB."));

                var storage = new SharePointContactStorage();
                var paymentIntentId = request.PaymentIntentId.Trim();
                var storedName = paymentIntentId + "_" + fileName;

                // Enforce the document quantity that was actually purchased.
                // A retry of the same deterministic filename remains idempotent,
                // but a different PDF cannot consume another slot after the
                // PaymentIntent's paid document entitlement is exhausted.
                var paymentFiles = storage.ListContactFiles(providerId, "Presupuesto")
                    .Where(x => x.Name.StartsWith(paymentIntentId + "_", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var sameFileExists = paymentFiles.Any(x =>
                    String.Equals(x.Name, storedName, StringComparison.OrdinalIgnoreCase));
                if (!sameFileExists && paymentFiles.Count >= verified.Price.DocumentCount)
                    return Content(HttpStatusCode.Conflict, PresupuestoError("document_limit_reached",
                        "The paid Presupuesto package has no remaining document slots."));

                var stored = storage.UploadContactFile(providerId, "Presupuesto", storedName, bytes, "application/pdf");
                DateTime createdUtc;
                if (String.IsNullOrWhiteSpace(stored.CreatedUtc)
                    || !DateTime.TryParse(stored.CreatedUtc, null,
                        System.Globalization.DateTimeStyles.RoundtripKind, out createdUtc))
                    createdUtc = DateTime.UtcNow;
                var retentionUntilUtc = createdUtc.AddYears(5);
                var metadata = JsonConvert.SerializeObject(new
                {
                    dataClass = "Presupuesto",
                    createdUtc = createdUtc.ToString("o"),
                    retentionUntilUtc = retentionUntilUtc.ToString("o"),
                    legalHold = false,
                    targetFileName = storedName,
                    paymentIntentId = paymentIntentId,
                    crmContactId = providerId.ToString("D")
                });
                storage.UploadContactFile(providerId, "Presupuesto", storedName + ".metadata.json",
                    Encoding.UTF8.GetBytes(metadata), "application/json");

                // Use a deterministic subject so a mobile retry after a timeout does not
                // create another CRM timeline note for the same paid PaymentIntent.
                var noteSubject = "Presupuesto " + paymentIntentId;
                var crmConnection = new BaseRepository().Connection;
                using (var crm = new OrganizationService(crmConnection))
                {
                    var existingNoteQuery = new QueryExpression("annotation")
                    {
                        ColumnSet = new ColumnSet(false),
                        TopCount = 1
                    };
                    existingNoteQuery.Criteria.AddCondition("objectid", ConditionOperator.Equal, providerId);
                    existingNoteQuery.Criteria.AddCondition("subject", ConditionOperator.Equal, noteSubject);
                    if (!crm.RetrieveMultiple(existingNoteQuery).Entities.Any())
                    {
                        var note = new Entity("annotation");
                        note["subject"] = noteSubject;
                        note["notetext"] = "Document: " + stored.Name + "\nSharePoint item ID: " + stored.ItemId
                            + "\nDrive ID: " + stored.DriveId + "\nCreated UTC: " + createdUtc.ToString("o")
                            + "\nRetention until UTC: " + retentionUntilUtc.ToString("o")
                            + "\nPaymentIntent: " + paymentIntentId
                            + "\nPrivate SharePoint URL: " + stored.WebUrl;
                        note["objectid"] = new EntityReference("contact", providerId);
                        crm.Create(note);
                    }
                }

                return Ok(new {
                    status = "stored",
                    contactId = providerId,
                    fileName = stored.Name,
                    driveId = stored.DriveId,
                    itemId = stored.ItemId,
                    createdUtc = createdUtc,
                    retentionUntilUtc = retentionUntilUtc
                });
            }
            catch (FormatException)
            {
                return Content(HttpStatusCode.BadRequest, PresupuestoError("invalid_file", "contentBase64 is not valid Base64."));
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Presupuesto SharePoint upload failed.");
                return Content(HttpStatusCode.BadGateway, PresupuestoError("storage_error", "The document could not be stored. Please retry."));
            }
        }

        private bool TryGetProvider(out Aspnetuserdetails userDetail, out Guid providerId)
        {
            userDetail = homeApiRepository.LoggedUserDetails(UserId);
            providerId = Guid.Empty;
            return userDetail != null
                && !string.IsNullOrWhiteSpace(userDetail.useridcrm)
                && Guid.TryParse(userDetail.useridcrm, out providerId)
                && providerId != Guid.Empty;
        }

        private object PresupuestoError(string status, string message)
        {
            return new
            {
                status = status,
                paid = false,
                message = message
            };
        }

        private string PresupuestoExceptionMessage(Exception ex)
        {
            // Stripe error messages are safe and useful for the apps;
            // other exception details stay server-side.
            if (ex is Stripe.StripeException && !string.IsNullOrWhiteSpace(ex.Message))
                return ex.Message;
            return "Could not process the Presupuesto payment. Please try again.";
        }

        private static string FirstNonEmpty(string first, string second)
        {
            return !string.IsNullOrWhiteSpace(first) ? first.Trim()
                : (!string.IsNullOrWhiteSpace(second) ? second.Trim() : string.Empty);
        }

        private static string TrimOrEmpty(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static bool IsEmail(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 254)
                return false;
            var at = value.IndexOf('@');
            return at > 0 && at == value.LastIndexOf('@')
                && value.IndexOf('.', at) > at + 1
                && !value.EndsWith(".", StringComparison.Ordinal)
                && value.IndexOf(' ') < 0;
        }
    }
}
