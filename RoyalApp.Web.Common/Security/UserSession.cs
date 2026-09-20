
using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Web.Mvc;
using System.Web.Security;
using System.Linq;
using System.ServiceModel.Channels;

namespace RoyalApps.Web.Common.Security
{
    public class UserSession : IUserSession
    {
        public UserSession(NHibernate.ISession session)
        {
            UserId = -1;
            if (UserId != -1)
            {
               
            }
        }

        public int UserId { get; private set; }
        public string Login { get; private set; }
    }
}