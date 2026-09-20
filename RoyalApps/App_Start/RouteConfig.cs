using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace RoyalApps
{
    public class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            routes.MapRoute(
               name: "Default",
               url: "{culture}/{controller}/{action}/{id}",
               defaults: new { culture = "pl", controller = "Home", action = "Index", id = UrlParameter.Optional }
            );

            routes.MapRoute(
                name: "Ajax",
                url: "Ajax/{culture}/{controller}/{action}/{id}",
                defaults: new { culture = "pl", controller = "Ajax", action = "Index", id = UrlParameter.Optional }
            );

        }
    }
}
