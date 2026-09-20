using System.Web.Http.Controllers;
using System.Web.Mvc;

namespace RoyalApps.Web.Common
{
    public interface IActionLogHelper
    {
        void LogEntry(ActionDescriptor actionDescriptor);
        void LogExit(ActionDescriptor actionDescriptor);
        void LogAction(ActionDescriptor actionDescriptor, string prefix);
    }
}