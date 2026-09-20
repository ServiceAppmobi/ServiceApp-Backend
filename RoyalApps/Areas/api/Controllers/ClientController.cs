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
using RoyalApps.Areas.api.Models.OrderModel;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using RoyalApps.Areas.api.Adapters;
using RoyalApps.Areas.api.Models.NotificationsModel;
using System.Web.Hosting;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// ClientController
    /// </summary>
    [ApiAuthorize]
    [Multilanguage]
    [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
    [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
    public class ClientController : ApiControllerBase
    {
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IClientApiRepository clientApiRepository;
        private readonly IPushNotificationAdapter pushNotificationAdapter;
        private readonly INotificationsRepository notificationsRepository;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="clientApiRepository"></param>
        /// <param name="notificationsRepository"></param>
        /// <param name="pushNotificationAdapter"></param>
        public ClientController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository, 
            IClientApiRepository clientApiRepository, IPushNotificationAdapter pushNotificationAdapter, INotificationsRepository notificationsRepository) 
            : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.clientApiRepository = clientApiRepository;
            this.pushNotificationAdapter = pushNotificationAdapter;
            this.notificationsRepository = notificationsRepository;
        }

        /// <summary>
        /// Get accepted orders
        /// </summary>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ServiceOrderAccepted>))]
        public IHttpActionResult GetAcceptedOrders()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = clientApiRepository.GetAcceptedOrders(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(result, Culture.Name);
            var list = Mapper.Map<List<ServiceOrderAccepted>>(result);
            return Ok(list);
        }

        /// <summary>
        /// Get pending orders
        /// </summary>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ServiceOrderPending>))]
        public IHttpActionResult GetPendingOrders()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = clientApiRepository.GetPendingOrders(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(result, Culture.Name);

            var list = Mapper.Map<List<ServiceOrderPending>>(result);

            return Ok(list);
        }

        /// <summary>
        /// Get compleated orders
        /// </summary>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ServiceOrderCompleatedToRating>))]
        public IHttpActionResult GetCompletedOrders()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = clientApiRepository.GetCompletedOrders(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(result, Culture.Name);
            var list = Mapper.Map<List<ServiceOrderCompleatedToRating>>(result);
            return Ok(list);
        }

        /// <summary>
        /// Set order start date, order end dateand issue description
        /// </summary>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult SetDatesAndIssueDescription(OrderRealizationDateRequest request)
        {
            string errorCode = OrderRealizationDateRequest.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = clientApiRepository.SetDatesAndIssueDescription(
                new Guid(userDetail.useridcrm), request.Id, Culture, request.StartDateTime.Value,
                request.EndDateTime, request.IssueDescription);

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
        /// For testing push notification on Android or Ios
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult TestPushing(OrderOpinionRequest request)
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            string message = Resources.GetString("PushClientSetOrderOpinionMessageText", Culture);
            var deviceRegistrations = notificationsRepository.GetUserDeviceRegistrations(new Guid(userDetail.useridcrm));

            var sendPushResult = pushNotificationAdapter.SendPush(deviceRegistrations, "Great Service!", PushActionType.ProviderServiceRating, request.Id.ToString());

            return Ok(new { sendPushResult, deviceRegistrations });
        }

        /// <summary>
        /// Set order opinion
        /// </summary>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult SetOrderOpinion(OrderOpinionRequest request)
        {
            string errorCode = OrderOpinionRequest.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = clientApiRepository.SetOrderOpinion(
                new Guid(userDetail.useridcrm), request.Id, Culture, request.Rating.Value, request.Opinion);

            if (result.IsSuccess)
            {
                string message = Resources.GetString("PushClientSetOrderOpinionMessageText", Culture);
                var deviceRegistrations = notificationsRepository.GetUserDeviceRegistrations(result.Content.UserId);

                var sendPushResult = pushNotificationAdapter.SendPush(deviceRegistrations, message, PushActionType.ProviderServiceRating, request.Id.ToString());
                
                return Ok(new { sendPushResult, deviceRegistrations });
            }
            else
            {
                return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
            }
        }

        /// <summary>
        /// Close order
        /// </summary>
        /// <param name="request">request</param>
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult CloseOrder(CloseOrderRequest request)
        {
            string errorCode = CloseOrderRequest.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = clientApiRepository.CloseOrder(new Guid(userDetail.useridcrm), request.Id, Culture);

            if (result.IsSuccess)
            {
                string message = Resources.GetString("PushClientCloseYourOrderMessageText", Culture);
                var deviceRegistrations = notificationsRepository.GetUserDeviceRegistrations(result.Content.UserId);

                var sendPushResult = pushNotificationAdapter.SendPush(deviceRegistrations, message, PushActionType.ProviderServiceClosed, request.Id.ToString());
                
                return Ok(new { sendPushResult, deviceRegistrations });
            }
            else
            {
                return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
            }
        }

        /// <summary>
        /// Delete pending order
        /// </summary>
        /// <param name="request"></param>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult DeletePendingOrder(DeleteOrderRequest request)
        {
            string errorCode = DeleteOrderRequest.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = clientApiRepository.DeletePendingOrder(new Guid(userDetail.useridcrm), request.Id, Culture);

            if (result.IsSuccess)
            {
                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
            }
        }
    }
}