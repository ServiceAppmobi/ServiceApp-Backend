using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.API.Models;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Web.Http;
using System.Web.Http.Controllers;
using System.Linq;
using System.Web;
using System.Security.Claims;
using System.Configuration;

namespace RoyalApps.Areas.api.Filters
{
    /// <summary>
    /// Claims authorize attribute
    /// </summary>
    public class ApiAuthorizeAttribute : AuthorizeAttribute
    {
        private List<AccountType> permittedRoles;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="roles">Operation permitted roles</param>
        public ApiAuthorizeAttribute(params AccountType [] roles)
        {
            permittedRoles = roles.ToList();
        }

        /// <summary>
        /// Indicates whether the specified control is authorized.
        /// </summary>
        /// <param name="actionContext"></param>
        /// <returns></returns>
        protected override bool IsAuthorized(HttpActionContext actionContext)
        {
            if (!base.IsAuthorized(actionContext))
            {
                return false;
            }

            if (!permittedRoles.Any())
            {
                return true;
            }

            var principal = HttpContext.Current.User as ClaimsPrincipal;

            var roleName = principal.Claims.Where(c => c.Type == CommonConsts.ClaimsRoleName)
                   .Select(c => c.Value).SingleOrDefault();

            if (!permittedRoles.Any(x => ((int)x).ToString() == roleName))
            {
                return false;
            }
            
            return true;
        }

        /// <summary>
        /// Processes requests that fail authorization.
        /// </summary>
        /// <param name="actionContext"></param>
        protected override void HandleUnauthorizedRequest(HttpActionContext actionContext)
        {
            var culture = ControllerCultureHelper.GetCultureFromRequest(actionContext.Request.Headers);
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;

            base.HandleUnauthorizedRequest(actionContext);
            actionContext.Response = actionContext.Request.CreateResponse(HttpStatusCode.Unauthorized,
                new ErrorMessage { Message = Resources.ErrorCodesResource.E501, Code = CommonConsts.E501 });
        }
    }
}