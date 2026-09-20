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

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="providerRepository"></param>
        public ProviderController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository, 
            IProviderRepository providerRepository, IPushNotificationAdapter pushNotificationAdapter,
            INotificationsRepository notificationsRepository)
            : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.providerRepository = providerRepository;
            this.pushNotificationAdapter = pushNotificationAdapter;
            this.notificationsRepository = notificationsRepository;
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
    }
}