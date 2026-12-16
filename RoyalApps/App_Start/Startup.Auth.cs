using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.Owin;
using Microsoft.Owin.Security.Cookies;
using Microsoft.Owin.Security.OAuth;
using Owin;
using RoyalApps.Providers;
using Microsoft.Owin.Security.Facebook;
using System.Threading.Tasks;
using System.Configuration;
using System.Net.Http;
using RoyalApps.Models;

namespace RoyalApps
{
    public partial class Startup
    {
        static Startup()
        {
            PublicClientId = "self";

            UserManagerFactory = () => new UserManager<IdentityUser>(new UserStore<IdentityUser>(new ApplicationDbContext()));

            OAuthOptions = new OAuthAuthorizationServerOptions
            {
                TokenEndpointPath = new PathString("/Token"),
                Provider = new ApplicationOAuthProvider(PublicClientId, UserManagerFactory),
                AuthorizeEndpointPath = new PathString("/api/Account/ExternalLogin"),
                AccessTokenExpireTimeSpan = TimeSpan.FromDays(12),
                AllowInsecureHttp = true,
                
            };
        }

        public static OAuthAuthorizationServerOptions OAuthOptions { get; private set; }

        public static Func<UserManager<IdentityUser>> UserManagerFactory { get; set; }

        public static string PublicClientId { get; private set; }

        // For more information on configuring authentication, please visit http://go.microsoft.com/fwlink/?LinkId=301864
        public void ConfigureAuth(IAppBuilder app)
        {
            // Enable the application to use a cookie to store information for the signed in user
            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,
                LoginPath = new PathString("/pl/Account/Login")
            });
            // Use a cookie to temporarily store information about a user logging in with a third party login provider
            app.UseExternalSignInCookie(DefaultAuthenticationTypes.ExternalCookie);

            // Enable the application to use bearer tokens to authenticate users
            app.UseOAuthBearerTokens(OAuthOptions);

            // Uncomment the following lines to enable logging in with third party login providers
            //app.UseMicrosoftAccountAuthentication(
            //    clientId: "",
            //    clientSecret: "");

            //app.UseTwitterAuthentication(
            //   consumerKey: "",
            //   consumerSecret: "");

            // Facebook app credentials come from server Web.config only
            // (FacebookWebAppId/FacebookWebAppSecret for the legacy web app,
            // falling back to FacebookAppId/FacebookSecret). Never hardcode
            // app secrets in source. If unconfigured/placeholder, skip
            // registering Facebook auth instead of crashing startup.
            var facebookAppId = ConfigurationManager.AppSettings["FacebookWebAppId"];
            var facebookAppSecret = ConfigurationManager.AppSettings["FacebookWebAppSecret"];
            if (string.IsNullOrWhiteSpace(facebookAppId)
                || facebookAppId.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0
                || string.IsNullOrWhiteSpace(facebookAppSecret)
                || facebookAppSecret.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                facebookAppId = ConfigurationManager.AppSettings["FacebookAppId"];
                facebookAppSecret = ConfigurationManager.AppSettings["FacebookSecret"];
            }
            if (!string.IsNullOrWhiteSpace(facebookAppId)
                && facebookAppId.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) < 0
                && !string.IsNullOrWhiteSpace(facebookAppSecret)
                && facebookAppSecret.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) < 0)
            {
                app.UseFacebookAuthentication(new FacebookAuthenticationOptions
                {
                    AppId = facebookAppId.Trim(),
                    AppSecret = facebookAppSecret.Trim(),
                    Scope = { "email" },
                    Provider = new FacebookAuthenticationProvider
                    {
                        OnAuthenticated = context =>
                        {
                            context.Identity.AddClaim(new System.Security.Claims.Claim("FacebookAccessToken", context.AccessToken));
                            return Task.FromResult(true);
                        }
                    }
                });
            }

            //app.UseGoogleAuthentication();
        }
    }
}
