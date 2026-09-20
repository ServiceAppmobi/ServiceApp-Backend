using FluentSecurity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace RoyalApps.Libs.Permissions
{
    public class PolicyViolationHandler : IPolicyViolationHandler
    {
        public ActionResult Handle(PolicyViolationException exception)
        {
            return
                new RedirectToRouteResult(
                    new RouteValueDictionary(new { action = "Index", controller = "ErrorPage", culture = "pl", error = exception.Message }));
        }
    }
}