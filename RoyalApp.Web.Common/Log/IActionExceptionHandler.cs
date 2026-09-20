

using System.Web.Mvc;
namespace RoyalApps.Web.Common
{
    public interface IActionExceptionHandler
    {
        void HandleException(ActionExecutedContext filterContext);
    }
}