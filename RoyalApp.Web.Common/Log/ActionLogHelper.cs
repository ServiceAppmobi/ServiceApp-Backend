using System.Web.Http.Controllers;
using log4net;
using System.Web.Mvc;

namespace RoyalApps.Web.Common
{
    public class ActionLogHelper : IActionLogHelper
    {
        public const string EnteringText = "ENTERING";
        public const string ExitingText = "EXITING";
        public const string LogTextFormatString = "{0} {1}::{2}";

        private readonly ILog _logger;

        public ActionLogHelper(ILog logger)
        {
            _logger = logger;
        }

        public void LogEntry(ActionDescriptor actionDescriptor)
        {
            LogAction(actionDescriptor, EnteringText);
        }

        public void LogExit(ActionDescriptor actionDescriptor)
        {
            LogAction(actionDescriptor, ExitingText);
        }

        public virtual void LogAction(ActionDescriptor actionDescriptor, string prefix)
        {
            _logger.DebugFormat(
                LogTextFormatString,
                prefix,
                actionDescriptor.ControllerDescriptor.ControllerType.FullName,
                actionDescriptor.ActionName);
        }
    }
}