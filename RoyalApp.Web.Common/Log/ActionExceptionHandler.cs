using System;
using System.Net;
using System.Net.Http;
using log4net;
using System.Web.Http;
using System.Web.Mvc;
using RoyalApps.Common;


namespace RoyalApps.Web.Common
{
    public class ActionExceptionHandler : IActionExceptionHandler
    {
        public const int MaxStatusDescriptionLength = 512;

        private readonly ILog _logger;
        private readonly IExceptionMessageFormatter _exceptionMessageFormatter;

        public bool ExceptionHandled { get; private set; }

        public ActionExceptionHandler(ILog logger, IExceptionMessageFormatter exceptionMessageFormatter)
        {
            _logger = logger;
            _exceptionMessageFormatter = exceptionMessageFormatter;
        }

        public void HandleException(ActionExecutedContext filterContext)
        {
            var exception = filterContext.Exception;
            if (exception == null) return;

            ExceptionHandled = true;

            _logger.Error("Exception occured:", exception);

            var reasonPhrase = _exceptionMessageFormatter.GetEntireExceptionStack(exception);
            if (reasonPhrase.Length > MaxStatusDescriptionLength)
            {
                reasonPhrase = reasonPhrase.Substring(0, MaxStatusDescriptionLength);
            }

            reasonPhrase = reasonPhrase.Replace(Environment.NewLine, " ");

           // filterContext.Result = new HttpResponseMessage() { StatusCode = HttpStatusCode.InternalServerError, ReasonPhrase = reasonPhrase};
     
        }
    }
}