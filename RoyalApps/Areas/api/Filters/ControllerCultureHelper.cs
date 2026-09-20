using NLog;
using RoyalApps.Areas.API;
using RoyalApps.Helpers;
using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Threading;
using System.Web.Http.Controllers;

namespace RoyalApps.Areas.api.Filters
{
    /// <summary>
    /// ControllerCultureHelper
    /// </summary>
    static class ControllerCultureHelper
    {
        private static Logger logger = LogManager.GetCurrentClassLogger();
        private const string Culture = "Culture";
        private const string PlCulture = "pl-PL";

        /// <summary>
        /// Set controller 
        /// </summary>
        /// <param name="actionContext"></param>
        public static void SetApiControllerBaseCulture(HttpActionContext actionContext)
        {
            ApiControllerBase cntlr;
            if ((cntlr = actionContext.ControllerContext.Controller as ApiControllerBase) != null)
            {
                cntlr.Culture = GetCultureFromRequest(actionContext.Request.Headers);

                cntlr.Culture.DateTimeFormat.ShortDatePattern = "dd-MM-yyyy";
                cntlr.Culture.DateTimeFormat.LongTimePattern = "HH:mm:ss";
                cntlr.Culture.DateTimeFormat.DateSeparator = "-";
                Thread.CurrentThread.CurrentCulture = cntlr.Culture;
                logger.Trace("Controller Culture Helper: " + cntlr.Culture);
                Thread.CurrentThread.CurrentCulture.NumberFormat.NumberDecimalSeparator = ",";
            }
        }

        /// <summary>
        /// Get CutureInfo from HttpRequestHeaders
        /// </summary>
        /// <param name="headers"></param>
        /// <returns></returns>
        public static CultureInfo GetCultureFromRequest(HttpRequestHeaders headers)
        {
            if (headers !=null && headers.Contains(Culture))
            {

                {
                    string headerCultureName = headers.GetValues(Culture).FirstOrDefault();
                    var cultureExist = CultureInfo.GetCultures(CultureTypes.AllCultures).Any(culture => string.Equals(culture.Name, headerCultureName, StringComparison.CurrentCultureIgnoreCase));

                    if(!cultureExist)
                    {
                        headerCultureName = headerCultureName.Replace("_", "-");
                        cultureExist = CultureInfo.GetCultures(CultureTypes.AllCultures).Any(culture => string.Equals(culture.Name, headerCultureName, StringComparison.CurrentCultureIgnoreCase));
                    }

                    return new CultureInfo(
                        cultureExist ? headerCultureName : TranslateHelper.DefaultCulture);

                }
            }
            else
            {
                return new CultureInfo(TranslateHelper.DefaultCulture);
            }
        }
    }
}