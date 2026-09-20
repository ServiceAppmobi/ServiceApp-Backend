using RoyalApps.Areas.API.Models;
using System.Web.Http;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Consts;
using System.Net;
using Swashbuckle.Swagger.Annotations;
using RoyalApps.Areas.api.Filters;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// AuthenticationController
    /// </summary>
    [Multilanguage]
    [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
    public class AuthenticationController : ApiControllerBase
    { 
        /// <summary>
        /// Parameterized constructor for DI
        /// </summary>
        /// <param name="homeRepository"></param>
        public AuthenticationController(IHomeRepository homeRepository) : base(homeRepository)
        { }

        /// <summary>
        /// Check if token is valid
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult IsTokenValid()
        {
            AuthorizationUser authUser = TokenIsValid(Request);
            if (authUser?.userStatus == CommonConsts.OK)
            {
                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return Content(HttpStatusCode.BadRequest,
                    new ErrorMessage
                    {
                        Code = CommonConsts.E280,
                        Message = ErrorCodeResources.GetString($"E{CommonConsts.E280}", Culture)
                    });
            }
        }
    }
}