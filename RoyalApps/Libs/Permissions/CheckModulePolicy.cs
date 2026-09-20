using FluentSecurity;
using FluentSecurity.Policy;
using NHibernate;
using RoyalApps.Models;
using RoyalApps.Repostories;
using RoyalApps.Web.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Routing;

namespace RoyalApps.Extensions
{
    public class CheckModulePolicy : ISecurityPolicy
    {
        /// <summary>
        /// Metoda sprawdza urpawnienia
        /// </summary>
        /// <param name="context">Aktualna zawartość uprawnień zalogowanego użytkownika</param>
        /// <returns>Obiekt PolicyResult</returns>
        public PolicyResult Enforce(ISecurityContext context)
        {
            RouteValueDictionary rvd = new RouteValueDictionary(context.Data);
            RouteValueDictionary rvdContext = rvd["RouteValues"] as RouteValueDictionary;
            var controllerName = rvdContext["controller"].ToString();
            var actionName = rvdContext["action"].ToString();

            var _checkPermissionManager = WebContainerManager.Get<ICheckPermissionManagerRepository>();         

            if (_checkPermissionManager.CheckSectionPermission(controllerName, actionName))
            {
                return PolicyResult.CreateSuccessResult(this);
            }
            else
            {
                return PolicyResult.CreateFailureResult(this, "Access denied!");
            }
        }
    }
}