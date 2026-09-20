using Microsoft.ApplicationInsights;
using System.Web.Http.ExceptionHandling;

namespace RoyalApps.Exceptions
{
    /// <summary>
    /// Exception logger fol logging errors in Application Insights
    /// </summary>
    public class AiExceptionLogger : ExceptionLogger
    {
        /// <summary>
        /// Logs the exception synchronously
        /// </summary>
        /// <param name="context">The exception logger context</param>
        public override void Log(ExceptionLoggerContext context)
        {
            var ai = new TelemetryClient();
            ai.TrackException(context.Exception);
        }
    }
}