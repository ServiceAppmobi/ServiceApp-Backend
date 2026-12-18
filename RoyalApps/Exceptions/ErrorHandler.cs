using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Filters;
using RoyalApps.Areas.API.Models;
using NLog;
using System;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Resources;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using System.Web.Http.ExceptionHandling;
using System.Web.Http.Results;

namespace RoyalApps.Exceptions
{
    /// <summary>
    /// Converts unhandled Web API exceptions to the existing public error response.
    /// </summary>
    public class ErrorHandler : IExceptionHandler
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        /// HandleAsync
        /// </summary>
        public Task HandleAsync(ExceptionHandlerContext context, CancellationToken cancellationToken)
        {
            // Record the exception type and stack only. Do not log request bodies,
            // headers, query strings, passwords, tokens, or exception messages.
            try
            {
                var details = new StringBuilder();
                var current = context.Exception;
                while (current != null)
                {
                    details.AppendLine(current.GetType().FullName);
                    details.AppendLine(current.StackTrace ?? "(no stack trace)");
                    current = current.InnerException;
                }

                var method = context.Request == null ? "(unknown)" : context.Request.Method.Method;
                var path = context.Request == null || context.Request.RequestUri == null
                    ? "(unknown)"
                    : context.Request.RequestUri.AbsolutePath;

                Logger.Error("Unhandled Web API exception. Method={0}; Path={1}; Exception={2}",
                    method, path, details.ToString());
            }
            catch
            {
                // Diagnostics must never prevent the standard API error response.
            }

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
