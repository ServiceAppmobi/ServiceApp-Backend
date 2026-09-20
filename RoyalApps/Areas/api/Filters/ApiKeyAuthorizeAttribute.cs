using NHibernate.Util;
using NLog;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.API.Models;
using System.Collections.Generic;
using System.Configuration;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Web.Http;
using System.Web.Http.Controllers;

namespace RoyalApps.Areas.api.Filters
{
    /// <summary>
    /// Api Key authorize attribute
    /// </summary>
    public class ApiKeyAuthorizeAttribute : AuthorizeAttribute
    {
        private static Logger logger = LogManager.GetCurrentClassLogger();


        /// <summary>
        /// Indicates whether the specified control is authorized.
        /// </summary>
        /// <param name="actionContext"></param>
        /// <returns></returns>
        protected override bool IsAuthorized(HttpActionContext actionContext)
        {
            logger.Trace("Logger Added: " + base.IsAuthorized(actionContext));
            if (!base.IsAuthorized(actionContext))
            {
                return false;
            }

            return IsAccessForApiRequest(actionContext);
        }

        /// <summary>
        /// Processes requests that fail authorization.
        /// </summary>
        /// <param name="actionContext"></param>
        protected override void HandleUnauthorizedRequest(HttpActionContext actionContext)
        {
            if (!IsAccessForApiRequest(actionContext))
            {
                var culture = ControllerCultureHelper.GetCultureFromRequest(actionContext.Request.Headers);
                Thread.CurrentThread.CurrentCulture = culture;
                Thread.CurrentThread.CurrentUICulture = culture;

                base.HandleUnauthorizedRequest(actionContext);
                actionContext.Response = actionContext.Request.CreateResponse(HttpStatusCode.Unauthorized,
                    new ErrorMessage { Message = Resources.ErrorCodesResource.E503, Code = CommonConsts.E503 });
            }
        }

        private bool IsAccessForApiRequest(HttpActionContext actionContext)
        {
            var validateApiKey = bool.Parse(ConfigurationManager.AppSettings["ValidateApiKey"]);
            if (validateApiKey)
            {
                IEnumerable<string> values;
                string key = ConfigurationManager.AppSettings["Api-Key"];
                if (actionContext.Request.Headers.TryGetValues("Api-Key", out values) 
                    && values.First().ToString() == key)
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }

            return true;
        }
    }
}