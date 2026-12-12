using FluentSecurity;
using Microsoft.ApplicationInsights.Extensibility;
using RoyalApps.Controllers;
using RoyalApps.Extensions;
using RoyalApps.Helpers;
using RoyalApps.Libs.Permissions;
using System;
using System.Configuration;
using System.Globalization;
using System.Threading;
using System.Web;
using System.Web.Http;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;

namespace RoyalApps
{
    public class MvcApplication : HttpApplication
    {
        protected void Application_Start()
        {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            AreaRegistration.RegisterAllAreas();
            GlobalConfiguration.Configure(WebApiConfig.Register);
            //GlobalFilters.Filters.Add(new RequireHttpsAttribute());
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);

            SecurityConfigurator.Configure(configuration =>
            {
                // Let FluentSecurity know how to get the authentication status of the current user
                configuration.GetAuthenticationStatusFrom(() => HttpContext.Current.User.Identity.IsAuthenticated);
                configuration.ForAllControllers().AddPolicy(new CheckModulePolicy());
                configuration.Advanced.ModifySecurityContext(x => x.Data.HttpVerb = HttpContext.Current.Request.HttpMethod);
                configuration.DefaultPolicyViolationHandlerIs(() => new PolicyViolationHandler());
            });
            GlobalFilters.Filters.Add(new HandleSecurityAttribute(), 0);

            TelemetryConfiguration.Active.InstrumentationKey = ConfigurationManager.AppSettings["iKey"];
            AutoMapperConfig.RegisterMappings();
        }

        /// <summary>
        /// Handler związany z kulturowością
        /// </summary>
        /// <param name="sender">sender</param>
        /// <param name="e">event</param>
        protected void Application_AcquireRequestState(object sender, EventArgs e)
        {
            var handler = Context.Handler as MvcHandler;
            var routeData = handler != null ? handler.RequestContext.RouteData : null;
            var routeCulture = routeData != null ? routeData.Values["culture"].ToString() : null;
            var languageCookie = HttpContext.Current.Request.Cookies["lang"];
            var userLanguages = HttpContext.Current.Request.UserLanguages;
            var correctCulture = CultureHelper.GetImplementedCulture(routeCulture);

            if (routeData != null && routeCulture != null && routeCulture != "signin-facebook" && languageCookie != null)
            {
                // Set the Culture based on a route, a cookie or the browser settings,
                // or default value if something went wrong
                var cultureInfo = new CultureInfo(
                    routeCulture ?? (languageCookie != null
                       ? languageCookie.Value
                       : userLanguages != null
                           ? userLanguages[1]
                           : "pl")
                );
                Thread.CurrentThread.CurrentUICulture = cultureInfo;
                Thread.CurrentThread.CurrentCulture = CultureInfo.CreateSpecificCulture(cultureInfo.Name);
            }
            if (routeCulture != correctCulture)
            {
                var cultureInfo = new CultureInfo(correctCulture);
                Thread.CurrentThread.CurrentUICulture = cultureInfo;
                Thread.CurrentThread.CurrentCulture = CultureInfo.CreateSpecificCulture(cultureInfo.Name);
                Request.RequestContext.RouteData.Values["culture"] = correctCulture;

            }
        }
    }
}