using System;
//using Microsoft.AspNet.Identity;
//using Microsoft.AspNet.Identity.EntityFramework;


namespace RoyalApps.Web.Common.Security
{
    public class MembershipAdapter : IMembershipInfoProvider
    {
        //private UserManager<IdentityUser> _userManager;
        //public MembershipAdapter(UserManager<IdentityUser> userManager)
        //{
        //    _userManager = userManager;
        //}
        //public MembershipUserWrapper GetUser(string username)
        //{
        //    var user = _userManager.Find<IdentityUser>(new UserLoginInfo();
        //    var user = Membership.GetUser(username);
        //    return CreateMembershipUserWrapper(user);
        //}

        //public MembershipUserWrapper GetUser(Guid userId)
        //{
        //    var user = Membership.GetUser(userId);
        //    return CreateMembershipUserWrapper(user);
        //}

        //public MembershipUserWrapper CreateMembershipUserWrapper(MembershipUser user)
        //{
        //    if (user == null)
        //    {
        //        return null;
        //    }

        //    return new MembershipUserWrapper
        //               {
        //                   UserId = Convert.ToInt32(user.ProviderUserKey.ToString()),
        //                   Email = user.Email,
        //                   Username = user.UserName
        //               };
        //}

        //public MembershipUserWrapper CreateUser(string username, string password, string email)
        //{
        //    var identityUser = new IdentityUser();
        //    identityUser.Logins = 
        //    var user = UserManager<IdentityUser>(new UserStore<
        //    var user = UserManager. Membership.CreateUser(username, password, email);
        //    return CreateMembershipUserWrapper(user);
        //}

        //public bool ValidateUser(string username, string password)
        //{
        //    return Membership.ValidateUser(username, password);
        //}

        //public string[] GetRolesForUser(string username)
        //{
        //    return Roles.GetRolesForUser(username);
        //}
    }
}
