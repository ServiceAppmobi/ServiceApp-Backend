using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.API.Models
{
    public class AccountInfo
    {
        public string userName { get; set; }
        public bool hasRegistered { get; set; }
        public string loginProvider { get; set; }
    }

    public class AuthorizationUser
    {
        public string userStatus { get; set; }
        public string userName { get; set; }
        public string userId { get; set; }
    }

}