using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Filters;
using RoyalApps.Areas.API.Models;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Resources;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using System.Web.Http.ExceptionHandling;
using System.Web.Http.Results;

namespace RoyalApps.Exceptions
{
    /// <summary>
    /// ErrorHandler
    /// </summary>
    public class ErrorHandler : IExceptionHandler
    {
        /// <summary>
        /// HandleAsync
        /// </summary>
        /// <param name="context"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public Task HandleAsync(ExceptionHandlerContext context, CancellationToken cancellationToken)
        {
            var culture = ControllerCultureHelper.GetCultureFromRequest(context.Request.Headers);
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
            var cultureName = culture.EnglishName.Split('(')[0].Trim().ToLower();
            ResourceManager errorCodeResources =
            new ResourceManager("Resources.ErrorCodesResource_" + cultureName, Assembly.Load("app_globalresources"));

            var result = new ErrorMessage
            {
                Code = CommonConsts.E500,
                Message = errorCodeResources.GetString($"E{CommonConsts.E500}", culture)
            };

            var jsonType = GlobalConfiguration.Configuration.Formatters.JsonFormatter;
            jsonType.SerializerSettings.Formatting = Newtonsoft.Json.Formatting.Indented;

            var response = context.Request.CreateResponse(HttpStatusCode.BadRequest, result, jsonType);
            context.Result = new ResponseMessageResult(response);

            return Task.FromResult(0);
        }
    }
}