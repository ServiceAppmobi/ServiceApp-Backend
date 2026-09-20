using System.Web.Http.Controllers;
using System.Web.Http.Filters;

namespace RoyalApps.Areas.api.Filters
{
    /// <summary>
    /// If culture is correct pl-PL culture then setting pl-PL otherwise setting en-US
    /// </summary>
    public class Multilanguage : ActionFilterAttribute
    {
        /// <summary>
        /// OnActionExecuting
        /// </summary>
        /// <param name="actionContext"></param>
        public override void OnActionExecuting(HttpActionContext actionContext)
        {
            ControllerCultureHelper.SetApiControllerBaseCulture(actionContext);
        }
    }
}