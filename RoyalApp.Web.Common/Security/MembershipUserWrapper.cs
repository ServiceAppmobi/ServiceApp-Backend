using System;

namespace RoyalApps.Web.Common.Security
{
    public class MembershipUserWrapper
    {
        //zmieniony z Guid na int
        public int UserId { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
    }
}