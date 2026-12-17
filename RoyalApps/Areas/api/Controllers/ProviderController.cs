using/**/CommonHelper=RoyalApps.Areas.api.Helpers.CommonHelper;
using/**/ErrorMessage=RoyalApps.Areas.api.Models.PaymentModel.ErrorMessage;
using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Areas.API.Repostories;
using System;
using System.Collections.Generic;
using System.Web.Http;
using RoyalApps.Helpers;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Filters;
using System.Net;
using Swashbuckle.Swagger.Annotations;
using AutoMapper;
using RoyalApps.Areas.api.Repositories.ProviderRepository;
using RoyalApps.Areas.api.Models.OrderModel;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Repositories.PaymentRepository;
using RoyalApps.Areas.api.Models.AccountModel;
using System.Linq;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Adapters;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using System.Web.Hosting;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// ProviderController
    /// </summary>
    public class ProviderController : ApiControllerBase
    {
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IProviderRepository providerRepository;
        private readonly IPushNotificationAdapter pushNotificationAdapter;
        private readonly INotificationsRepository notificationsRepository;
        private readonly IPaymentRepository paymentRepository;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="providerRepository"></param>
        public ProviderController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository, 
            IProviderRepository providerRepository, IPushNotificationAdapter pushNotificationAdapter,
            INotificationsRepository notificationsRepository, IPaymentRepository paymentRepository)
            : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.providerRepository = providerRepository;
            this.pushNotificationAdapter = pushNotificationAdapter;
            this.notificationsRepository = notificationsRepository;
            this.paymentRepository = paymentRepository;
        }

        /// <summary>
        /// Lista zakończonych zleceń przez wykonawcę
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ProviderServiceModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetCompletedOrders()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.GetCompletedOrders(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(result, Culture.Name);

            var list = Mapper.Map<List<ProviderServiceModel>>(result);

            return Ok(list);
        }

        /// <summary>
        /// Szczegóły zakończonego zlecenia
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(ProviderServiceModelDetails))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetCompletedOrderDetails(OrderRequestBase request)
        {
            string errorCode = OrderRequestBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.GetCompletedOrderDetails(new Guid(userDetail.useridcrm), request.Id, Culture);

            if (result.FirstOrDefault() == null)
            {
                return BadRequestApiResponse(CommonConsts.E258);
            }

            TranslateHelper.Translate(result, Culture.Name);

            var orderDetails = Mapper.Map<List<ProviderServiceModelDetails>>(result).First();
            orderDetails.photos = GetPhotos(request.Id);

            return Ok(orderDetails);
        }

        /// <summary>
        /// Akceptacja zlecenia przez wykonawce
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult AcceptOrder(OrderRequestBase request)
        {
            string errorCode = OrderRequestBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.AcceptOrder(new Guid(userDetail.useridcrm), request.Id, Culture);

            if (result.IsSuccess)
            {
                var deviceRegistrations = notificationsRepository.GetUserDeviceRegistrations(new Guid(result.ErrorMessage.Message));
                string message = Resources.GetString("PushProviderAcceptedYourServiceMessageText", Culture);
                var sendPushResult = pushNotificationAdapter.SendPush(deviceRegistrations, message);
                return Ok(new { sendPushResult, deviceRegistrations });
            }

            return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
        }

        /// <summary>
        /// Mark order as paid
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult MarkOrderAsPaid(OrderRequestBase request)
        {
            string errorCode = OrderRequestBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            providerRepository.MarkOrderAsPaid(request.Id);
            return StatusCode(HttpStatusCode.NoContent);
        }

        /// <summary>
        /// Odrzucenie zlecenia przez wykonawce
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult RejectOrder(OrderRequestBase request)
        {
            string errorCode = OrderRequestBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.RejectOrder(new Guid(userDetail.useridcrm), request.Id, Culture);

            if (result.IsSuccess)
            {
                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
            }
        }

        /// <summary>
        /// Lista zleceń oczekujących na akceptacje wykonawcy
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ProviderServiceModelExt>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetPendingOrders()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.GetPendingOrders(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(result, Culture.Name);

            var list = Mapper.Map<List<ProviderServiceModelExt>>(result);

            return Ok(list);
        }

        /// <summary>
        /// Lista zleceń zaakceptowanych przez wykonawce
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ProviderServiceModelExt>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetAcceptedOrders()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.GetAcceptedOrders(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(result, Culture.Name);

            var list = Mapper.Map<List<ProviderServiceModelExt>>(result);

            return Ok(list);
        }

        /// <summary>
        /// Pobieranie sczegółów zlecenia zaakceptowanego przez wykonawce
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        //[AllowAnonymous]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(ProviderAcceptedOrderDetails))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetAcceptedOrderDetails(OrderRequestBase request)
        {
            string errorCode = OrderRequestBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.GetAcceptedOrderDetails(new Guid(userDetail.useridcrm), request.Id, Culture);

            if (result == null)
            {
                return BadRequestApiResponse(CommonConsts.E258);
            }

            var resultList = new List<ServiceOrderToTranslate> { result };
            TranslateHelper.Translate(resultList, Culture.Name);
            var translatedList = Mapper.Map<List<ProviderAcceptedOrderDetails>>(resultList).FirstOrDefault();

            translatedList.photos = GetPhotos(request.Id);

            return Ok(translatedList);
        }

        /// <summary>
        /// Pobieranie sczegółów zlecenia oczekującego na akceptacje wykonawcy
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(ProviderPendingOrderDetails))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetPendingOrderDetails(OrderRequestBase request)
        {
            string errorCode = OrderRequestBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.GetPendingOrderDetails(new Guid(userDetail.useridcrm), request.Id, Culture);

            if (result == null)
            {
                return BadRequestApiResponse(CommonConsts.E258);
            }

            var resultList = new List<ServiceOrderToTranslate> { result };
            TranslateHelper.Translate(resultList, Culture.Name);
            var translatedList = Mapper.Map<List<ProviderPendingOrderDetails>>(resultList).FirstOrDefault();

            translatedList.photos = GetPhotos(request.Id);

            return Ok(translatedList);
        }

        /// <summary>
        /// Get order accept cost
        /// </summary>
        /// <returns></returns>
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(OrderAcceptCost))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetOrderAcceptCost()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = providerRepository.GetOrderAcceptCost(new Guid(userDetail.useridcrm));

            return Ok(result);
        }

        /// <summary>
        /// Start accepting an order (iOS/Android acceptance checkout).
        /// Already accepted or no acceptance fee: the order is accepted
        /// immediately. Fee required: a Stripe card PaymentIntent is created
        /// and returned; the order is NOT accepted until VerifyAcceptance
        /// confirms the payment. For BRL the apps may instead pay by PIX via
        /// POST /api/PixPayment/AcceptancePix.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Provider/AcceptanceCheckout")]
        public IHttpActionResult AcceptanceCheckout(OrderRequestBase request)
        {
            string errorCode = OrderRequestBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
                return BadRequestApiResponse(errorCode);

            try
            {
                Aspnetuserdetails userDetail;
                Guid providerId;
                if (!TryGetProvider(out userDetail, out providerId))
                    return Content(HttpStatusCode.BadRequest, AcceptanceError("invalid", "Provider account not found."));

                var state = providerRepository.GetAcceptanceState(providerId, request.Id);
                if (state.AlreadyAccepted)
                    return Ok(AcceptedResponse(request.Id));

                var stateError = AcceptanceStateError(state);
                if (stateError != null)
                    return stateError;

                if (!state.PaymentRequired)
                    return AcceptAndRespond(providerId, request.Id, false);

                var customerId = paymentRepository.EnsureStripeCustomer(userDetail);
                if (string.IsNullOrWhiteSpace(customerId))
                    return Content(HttpStatusCode.BadGateway,
                        AcceptanceError("error", "Could not create a Stripe customer for this account."));

                var paymentResult = paymentRepository.CreatePaymentIntent(customerId, providerId, request.Id);
                var paymentData = paymentResult != null ? paymentResult.data as StripePaymentIntentData : null;
                if (paymentResult == null || paymentResult.status == CommonConsts.ERROR
                    || paymentData == null || paymentData.PaymentIntent == null)
                {
                    return Content(HttpStatusCode.BadRequest, AcceptanceError("error",
                        paymentResult != null && !string.IsNullOrWhiteSpace(paymentResult.message)
                            ? paymentResult.message
                            : "Unable to create the acceptance payment."));
                }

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

                var paymentIntent = paymentData.PaymentIntent;
                var amountMinor = paymentData.Amount.HasValue
                    ? (long)paymentData.Amount.Value : paymentIntent.Amount;
                var currency = !string.IsNullOrWhiteSpace(paymentData.Currency)
                    ? paymentData.Currency.ToUpperInvariant()
                    : (paymentIntent.Currency ?? string.Empty).ToUpperInvariant();

                return Ok(new
                {
                    paymentRequired = true,
                    status = "pending_payment",
                    accepted = false,
                    paid = false,
                    orderId = request.Id,
                    acceptanceId = paymentIntent.Id,
                    paymentIntentId = paymentIntent.Id,
                    clientSecret = paymentIntent.ClientSecret,
                    publishableKey = CommonHelper.GetStripePublishableKey(),
                    currency = currency,
                    totalAmountMinor = amountMinor,
                    amountCents = amountMinor,
                    amount = amountMinor,
                    customerId = customerId,
                    ephemeralKeySecret = ephemeralKeySecret,
                    customer = new { id = customerId, ephemeralKeySecret = ephemeralKeySecret }
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.BadGateway, AcceptanceError("error", AcceptanceExceptionMessage(ex)));
            }
        }

        /// <summary>
        /// Confirm an acceptance payment. The order is accepted only when
        /// Stripe confirms the acceptance fee was truly paid (card intent, or
        /// the matching PIX intent for PIX payments). A pending payment
        /// returns 402 with status "pending" and paid=false, because the
        /// apps treat a 2xx verify response as paid/accepted.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Provider/VerifyAcceptance")]
        public IHttpActionResult VerifyAcceptance(AcceptanceVerifyRequest request)
        {
            if (request == null || request.Id == Guid.Empty)
                return BadRequestApiResponse(CommonConsts.E168);

            try
            {
                Aspnetuserdetails userDetail;
                Guid providerId;
                if (!TryGetProvider(out userDetail, out providerId))
                    return Content(HttpStatusCode.BadRequest, AcceptanceError("invalid", "Provider account not found."));

                var state = providerRepository.GetAcceptanceState(providerId, request.Id);
                if (state.AlreadyAccepted)
                    return Ok(AcceptedResponse(request.Id));

                var stateError = AcceptanceStateError(state);
                if (stateError != null)
                    return stateError;

                if (!state.PaymentRequired)
                    return AcceptAndRespond(providerId, request.Id, false);

                var customerId = paymentRepository.EnsureStripeCustomer(userDetail);
                var verify = paymentRepository.VerifyAcceptancePayment(
                    request.AcceptanceId, customerId, providerId, request.Id, state.CountryName);

                if (verify != null && verify.Outcome == "paid")
                    return AcceptAndRespond(providerId, request.Id, true);

                if (verify != null && verify.Outcome == "pending")
                {
                    return Content((HttpStatusCode)402, new
                    {
                        paymentRequired = true,
                        status = "pending",
                        accepted = false,
                        paid = false,
                        orderId = request.Id,
                        message = !string.IsNullOrWhiteSpace(verify.Message)
                            ? verify.Message : "Payment not completed yet."
                    });
                }

                return Content(HttpStatusCode.BadRequest, AcceptanceError("invalid",
                    verify != null && !string.IsNullOrWhiteSpace(verify.Message)
                        ? verify.Message : "The acceptance payment could not be verified."));
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.BadGateway, AcceptanceError("error", AcceptanceExceptionMessage(ex)));
            }
        }

        /// <summary>
        /// Cancel a not-yet-paid acceptance payment. Never un-accepts an
        /// order that was already accepted.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/Provider/CancelAcceptance")]
        public IHttpActionResult CancelAcceptance(AcceptanceVerifyRequest request)
        {
            if (request == null || request.Id == Guid.Empty)
                return BadRequestApiResponse(CommonConsts.E168);

            try
            {
                Aspnetuserdetails userDetail;
                Guid providerId;
                if (!TryGetProvider(out userDetail, out providerId))
                    return Content(HttpStatusCode.BadRequest, AcceptanceError("invalid", "Provider account not found."));

                var state = providerRepository.GetAcceptanceState(providerId, request.Id);
                if (state.AlreadyAccepted)
                    return Ok(AcceptedResponse(request.Id));

                var stateError = AcceptanceStateError(state);
                if (stateError != null)
                    return stateError;

                var cancel = paymentRepository.CancelAcceptancePayment(
                    request.AcceptanceId, userDetail.StripeCustomerId, providerId, request.Id);

                if (cancel == null || !cancel.Success)
                {
                    var statusCode = cancel != null && cancel.Status == "not_found"
                        ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest;
                    return Content(statusCode, AcceptanceError(
                        cancel != null && !string.IsNullOrWhiteSpace(cancel.Status) ? cancel.Status : "error",
                        cancel != null && !string.IsNullOrWhiteSpace(cancel.Message)
                            ? cancel.Message : "The acceptance payment could not be cancelled."));
                }

                return Ok(new
                {
                    status = cancel.Status,
                    accepted = false,
                    paid = cancel.Status == "succeeded",
                    orderId = request.Id
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.BadGateway, AcceptanceError("error", AcceptanceExceptionMessage(ex)));
            }
        }

        /// <summary>
        /// Create a PIX payment for the acceptance fee (Brazil/BRL only).
        /// Returns the PIX copy-paste code; the apps then poll
        /// VerifyAcceptance with the original card acceptanceId, which also
        /// finds this succeeded PIX intent. The order is not accepted here.
        /// </summary>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [Route("api/PixPayment/AcceptancePix")]
        public IHttpActionResult AcceptancePix(AcceptancePixRequest request)
        {
            if (request == null || request.Id == Guid.Empty)
                return BadRequestApiResponse(CommonConsts.E168);

            var taxIdDigits = new string((request.TaxId ?? string.Empty).Where(char.IsDigit).ToArray());
            if (string.IsNullOrWhiteSpace(request.PayerName)
                || string.IsNullOrWhiteSpace(request.PayerEmail)
                || !request.PayerEmail.Contains("@")
                || (taxIdDigits.Length != 11 && taxIdDigits.Length != 14))
            {
                return Content(HttpStatusCode.BadRequest, AcceptanceError("invalid",
                    "Payer name, a valid payer email and a CPF (11 digits) or CNPJ (14 digits) tax id are required."));
            }

            try
            {
                Aspnetuserdetails userDetail;
                Guid providerId;
                if (!TryGetProvider(out userDetail, out providerId))
                    return Content(HttpStatusCode.BadRequest, AcceptanceError("invalid", "Provider account not found."));

                var state = providerRepository.GetAcceptanceState(providerId, request.Id);
                if (state.AlreadyAccepted)
                {
                    return Ok(new
                    {
                        status = "paid",
                        accepted = true,
                        paid = true,
                        pixCode = string.Empty,
                        orderId = request.Id
                    });
                }

                var stateError = AcceptanceStateError(state);
                if (stateError != null)
                    return stateError;

                if (!state.PaymentRequired)
                {
                    // The PIX screen only treats paid/succeeded as completed.
                    return AcceptAndRespond(providerId, request.Id, false, true);
                }

                var customerId = paymentRepository.EnsureStripeCustomer(userDetail);
                if (string.IsNullOrWhiteSpace(customerId))
                    return Content(HttpStatusCode.BadGateway,
                        AcceptanceError("error", "Could not create a Stripe customer for this account."));

                var pixResult = paymentRepository.CreateAcceptancePixPaymentIntent(
                    customerId, providerId, request.Id, state.CountryName,
                    request.PayerName.Trim(), request.PayerEmail.Trim(), taxIdDigits);
                var pixData = pixResult != null ? pixResult.data as AcceptancePixData : null;
                if (pixResult == null || pixResult.status == CommonConsts.ERROR
                    || pixData == null || pixData.PaymentIntent == null)
                {
                    return Content(HttpStatusCode.BadRequest, AcceptanceError("error",
                        pixResult != null && !string.IsNullOrWhiteSpace(pixResult.message)
                            ? pixResult.message
                            : "Unable to create the PIX acceptance payment."));
                }

                var pixStatus = pixData.PaymentIntent.Status;
                if (string.Equals(pixStatus, "succeeded", StringComparison.OrdinalIgnoreCase))
                    pixStatus = "paid";

                return Ok(new
                {
                    status = pixStatus,
                    accepted = false,
                    paid = pixStatus == "paid",
                    orderId = request.Id,
                    acceptanceId = pixData.PaymentIntent.Id,
                    paymentIntentId = pixData.PaymentIntent.Id,
                    originalAcceptanceId = request.AcceptanceId,
                    pixCode = pixData.PixCode ?? string.Empty,
                    qrImageUrl = pixData.QrImageUrl,
                    expiresAt = pixData.ExpiresAt,
                    currency = pixData.Currency,
                    totalAmountMinor = pixData.AmountMinor,
                    amountCents = pixData.AmountMinor
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.BadGateway, AcceptanceError("error", AcceptanceExceptionMessage(ex)));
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

        private object AcceptedResponse(Guid orderId, bool pixResponse = false)
        {
            return new
            {
                paymentRequired = false,
                status = pixResponse ? "paid" : "accepted",
                accepted = true,
                paid = true,
                orderId = orderId
            };
        }

        private object AcceptanceError(string status, string message)
        {
            return new
            {
                paymentRequired = true,
                status = status,
                accepted = false,
                paid = false,
                message = message
            };
        }

        private IHttpActionResult AcceptanceStateError(AcceptanceOrderState state)
        {
            if (state == null || !state.Found || !state.BelongsToProvider)
            {
                return Content(HttpStatusCode.NotFound,
                    AcceptanceError("not_found", "Order not found for this provider."));
            }
            if (state.IsUnavailable)
            {
                return Content(HttpStatusCode.Conflict,
                    AcceptanceError("unavailable", "This order is closed or no longer available."));
            }
            if (state.IsInactive)
            {
                return Content(HttpStatusCode.Conflict,
                    AcceptanceError("unavailable", "This order is no longer available for this provider."));
            }
            return null;
        }

        private IHttpActionResult AcceptAndRespond(Guid providerId, Guid orderId, bool paid, bool pixResponse = false)
        {
            var result = providerRepository.AcceptOrder(providerId, orderId, Culture);

            if (result != null && result.IsSuccess)
            {
                try
                {
                    Guid clientUserId;
                    if (result.ErrorMessage != null
                        && Guid.TryParse(result.ErrorMessage.Message, out clientUserId))
                    {
                        var deviceRegistrations = notificationsRepository.GetUserDeviceRegistrations(clientUserId);
                        string message = Resources.GetString("PushProviderAcceptedYourServiceMessageText", Culture);
                        pushNotificationAdapter.SendPush(deviceRegistrations, message);
                    }
                }
                catch (Exception)
                {
                    // The order is accepted; a failed push must not undo that.
                }
                return Ok(AcceptedResponse(orderId, pixResponse));
            }

            // Lost a race with a parallel accept/verify: already accepted is
            // still success for the apps.
            var state = providerRepository.GetAcceptanceState(providerId, orderId);
            if (state != null && state.AlreadyAccepted)
                return Ok(AcceptedResponse(orderId, pixResponse));

            return Content(HttpStatusCode.Conflict, new
            {
                paymentRequired = !paid,
                status = "accept_failed",
                accepted = false,
                paid = paid,
                orderId = orderId,
                message = result != null && result.ErrorMessage != null
                    && !string.IsNullOrWhiteSpace(result.ErrorMessage.Message)
                    ? result.ErrorMessage.Message
                    : "The order could not be accepted."
            });
        }

        private string AcceptanceExceptionMessage(Exception ex)
        {
            // Stripe error messages are safe and useful for the apps; other
            // exception details stay server-side.
            if (ex is Stripe.StripeException && !string.IsNullOrWhiteSpace(ex.Message))
                return ex.Message;
            return "Could not process the acceptance payment. Please try again.";
        }
    }
}
