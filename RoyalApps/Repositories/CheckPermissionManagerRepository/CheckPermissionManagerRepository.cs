using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using NHibernate;
using NHibernate.Linq;
using RoyalApps.Model;
using RoyalApps.Web.Common.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Xrm;
using RoyalApps.Models;
using RoyalApps.Helpers;
using System.Resources;
using System.Reflection;

namespace RoyalApps.Repostories
{
    public class CheckPermissionManagerRepository : ICheckPermissionManagerRepository
    {
        private readonly ISession _session;
        public CheckPermissionManagerRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// Sprawdzenie uprawnień
        /// </summary>
        /// <param name="sectionController">kontroler</param>
        /// <param name="sectionAction">sekcja</param>
        /// <returns>bool</returns>
        public bool CheckSectionPermission(string sectionController, string sectionAction)
        {
            if (_session != null)
            {
                var section = _session.Query<Aspnetsections>().Where(x => x.sectioncontroller == sectionController && x.sectionaction == sectionAction).SingleOrDefault();
                if (section != null && section.sectionaccessforall == 1)
                {
                    return true;
                }
                else
                {
                    var sessionContainer = HttpContext.Current.Session["SessionContainer"] as SessionContainer;

                    if (sessionContainer == null)
                    {
                        return false;
                    }

                    var roleName = sessionContainer.UserPanel;
                    var rolePermission = _session.Query<Aspnetrolepermission>().Where(x => x.aspnetroles.name == roleName && x.aspnetsections.sectioncontroller == sectionController && x.aspnetsections.sectionaction == sectionAction).FirstOrDefault();
                    if (rolePermission == null || rolePermission.rolepermissionstatus != 1)
                    {
                        return false;
                        //// double check role by converting english text into Police language
                        //var roleNameInPolice = CommonHelper.TransformRoleEnglishToPolish(sessionContainer.UserPanel);
                        //rolePermission = _session.Query<Aspnetrolepermission>().Where(x => x.aspnetroles.name == roleNameInPolice && x.aspnetsections.sectioncontroller == sectionController && x.aspnetsections.sectionaction == sectionAction).FirstOrDefault();
                        //if (rolePermission == null || rolePermission.rolepermissionstatus != 1)
                        //{
                        //    return false;
                        //}
                        //else
                        // return true;
                    }
                    else
                    {
                        return true;
                    }
                }
            }
            else
            {
                return false;
            }
        }
    
    }
}