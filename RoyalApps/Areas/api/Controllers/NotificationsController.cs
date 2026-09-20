using log4net;
using RoyalApps.Areas.api.Filters;
using RoyalApps.Areas.api.Models.NotificationsModel;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.API.Repostories;
using RoyalApps.Model;
using RoyalApps.Repostories;
using Swashbuckle.Swagger.Annotations;
using System;
using System.Net;
using System.Web.Http;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// NotificationsController
    /// </summary>
    public class NotificationsController : ApiControllerBase
    {
        private readonly INotificationsRepository notificationsRepository;
        private readonly IHomeApiRepository homeApiRepository;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="notificationsRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="homeApiRepository"></param>
        public NotificationsController(IHomeRepository homeRepository,
            INotificationsRepository notificationsRepository, IHomeApiRepository homeApiRepository) 
            : base(homeRepository)
        {
            this.notificationsRepository = notificationsRepository;
            this.homeApiRepository = homeApiRepository;
        }

        /// <summary>
        /// Rejestraja urządzenia do systemu powiadomień push
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult RegisterOrUpdateDevice(DeviceRegistration request)
        {
            string error = DeviceRegistration.IsValid(request);
            if (!string.IsNullOrWhiteSpace(error))
            {
                var errorResult = new ErrorMessage
                {
                    Code = error,
                    Message = ErrorCodeResources.GetString($"{error}", Culture)
                };
                return Content(HttpStatusCode.BadRequest, errorResult);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = notificationsRepository.RegisterOrUpdateDevice(request, new Guid(userDetail.useridcrm), Culture);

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
        /// Skasowanie urządzenie z systemu powiadomień Push
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult DeleteDevice(DeviceRegistrationBase request)
        {
            string error = DeviceRegistrationBase.IsValid(request);
            if (!string.IsNullOrWhiteSpace(error))
            {
                var errorResult = new ErrorMessage
                {
                    Code = error,
                    Message = ErrorCodeResources.GetString($"E{error}", Culture)
                };
                return Content(HttpStatusCode.BadRequest, errorResult);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = notificationsRepository.DeleteDevice(request.DeviceId, new Guid(userDetail.useridcrm), Culture);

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