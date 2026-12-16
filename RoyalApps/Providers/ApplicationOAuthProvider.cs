using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.Owin.Security;
using Microsoft.Owin.Security.Cookies;
using Microsoft.Owin.Security.OAuth;
using Microsoft.Xrm.Client;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.API.Models;
using RoyalApps.Models;
using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Web.Http;

namespace RoyalApps.Providers
{
    public class ApplicationOAuthProvider : OAuthAuthorizationServerProvider
    {
        private readonly string _publicClientId;
        private readonly Func<UserManager<IdentityUser>> _userManagerFactory;
       // Microsoft.Xrm.Client.CrmServiceClient connection = CrmServiceClientBuilder.GetConnection();

        private UserManager<ApplicationUser> UserManager;
        public ApplicationOAuthProvider(string publicClientId, Func<UserManager<IdentityUser>> userManagerFactory)
        {
            if (publicClientId == null)
            {
                throw new ArgumentNullException("publicClientId");
            }

            if (userManagerFactory == null)
            {
                throw new ArgumentNullException("userManagerFactory");
            }

            _publicClientId = publicClientId;
            _userManagerFactory = userManagerFactory;
        }

        public override async Task GrantResourceOwnerCredentials(OAuthGrantResourceOwnerCredentialsContext context)
        {

            using (UserManager<IdentityUser> userManager = _userManagerFactory())
            {
                // Password is mandatory on the public /Token endpoint. Social /
                // SMS-verified logins issue tokens server-side in
                // AccountController after verifying the external proof; they
                // must never rely on an empty-password grant here.
                if (string.IsNullOrWhiteSpace(context.UserName)
                    || string.IsNullOrWhiteSpace(context.Password))
                {
                    context.SetError(CommonConsts.E107, "The user name or password is incorrect.");
                    return;
                }

                IdentityUser user;
                try
                {
                    user = await userManager.FindAsync(context.UserName, context.Password);
                }
                catch (Exception)
                {
                    context.SetError(CommonConsts.E109);
                    return;
                }
                if (user == null)
                {
                    context.SetError(CommonConsts.E107, "The user name or password is incorrect.");
                    return;
                }

                ClaimsIdentity oAuthIdentity = await userManager.CreateIdentityAsync(user,
                    context.Options.AuthenticationType);
                ClaimsIdentity cookiesIdentity = await userManager.CreateIdentityAsync(user,
                    CookieAuthenticationDefaults.AuthenticationType);
                try
                {
                    IHomeRepository homeRepository = (IHomeRepository)GlobalConfiguration.Configuration.DependencyResolver.GetService(typeof(IHomeRepository));
                    AccountTypeModel accountModel = homeRepository.GetUserCrmAccountType(user.UserName);
                    AuthenticationProperties properties = CreateProperties(user.UserName, accountModel);
                    AuthenticationTicket ticket = new AuthenticationTicket(oAuthIdentity, properties);

                    if (accountModel.id.HasValue)
                    {
                        oAuthIdentity.AddClaim(new Claim("Role", accountModel.id.Value.ToString()));
                        cookiesIdentity.AddClaim(new Claim("Role", accountModel.id.Value.ToString()));
                    }

                    context.Validated(ticket);
                    context.Request.Context.Authentication.SignIn(cookiesIdentity);
                }
                catch
                {
                    context.SetError(CommonConsts.E110);
                    return;
                }
            }
        }

        public override Task TokenEndpoint(OAuthTokenEndpointContext context)
        {
            foreach (KeyValuePair<string, string> property in context.Properties.Dictionary)
            {
                context.AdditionalResponseParameters.Add(property.Key, property.Value);
            }

            return Task.FromResult<object>(null);
        }

        public override Task ValidateClientAuthentication(OAuthValidateClientAuthenticationContext context)
        {
            // Resource owner password credentials does not provide a client ID.
            if (context.ClientId == null)
            {
                context.Validated();
            }

            return Task.FromResult<object>(null);
        }

        public override Task ValidateClientRedirectUri(OAuthValidateClientRedirectUriContext context)
        {
            if (context.ClientId == _publicClientId)
            {
                Uri expectedRootUri = new Uri(context.Request.Uri, "/");

                if (expectedRootUri.AbsoluteUri == context.RedirectUri)
                {
                    context.Validated();
                }
            }

            return Task.FromResult<object>(null);
        }

        public static AuthenticationProperties CreateProperties(string userName, AccountTypeModel accountType)
        {
            IDictionary<string, string> data = new Dictionary<string, string>
            {
                { "userName", userName },
                { "accountTypeId", accountType.id.HasValue ? accountType.id.ToString() : string.Empty}

            };
            return new AuthenticationProperties(data);
        }
    }
}