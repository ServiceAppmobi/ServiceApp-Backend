using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Newtonsoft.Json;
using RoyalApps.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Resources;
using System.Threading.Tasks;
using System.Web;

namespace RoyalApps.Areas.API.Models
{
    public class Token
    {
      
        public UserManager<ApplicationUser> UserManager { get; private set; }
        private ApplicationDbContext dbContext = new ApplicationDbContext();
        
        /// <summary>
        /// Metoda sprawdza czy token jest prawidlowy, jesli tak to wyciaga z niego UserName i zwraca status ok/error
        /// </summary>
        /// <param name="token">Token</param>
        /// <returns>status oraz idczesterowe</returns>
        [Obsolete("Use [Authorize] or ApiControllerBase.IsTokenValid instead.",true)]
        public AuthorizationUser UserExists(string token)
        {
            try
            {
                AccountInfo deserializeduserInfo = JsonConvert.DeserializeObject<AccountInfo>(GetUserInfo(token));
                AuthorizationUser authorizationUser = new AuthorizationUser();

                if (deserializeduserInfo.hasRegistered)
                {
                    IdentityUser user = dbContext.Users.Where(x => x.UserName == deserializeduserInfo.userName).SingleOrDefault();
               
                    authorizationUser.userStatus = "OK";
                    authorizationUser.userName = user.UserName;
                    authorizationUser.userId = user.Id;

                    return authorizationUser;
                }
                else
                {
                    authorizationUser.userStatus = "Error 001";
                    authorizationUser.userName = string.Empty;
                    authorizationUser.userId = string.Empty;

                    return authorizationUser;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Pobranie informacji z Tokena
        /// </summary>
        /// <remarks>obsolete</remarks>
        /// <param name="token">Token</param>
        /// <returns></returns>
        [Obsolete("Use [Authorize] instead.",true)]
        static string GetUserInfo(string token)
        {
            try
            {
                using (var client = new HttpClient())
                {
                    string[] tempToken = token.Split(' ');
                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tempToken[1]);
                    //var response = client.GetAsync("http://localhost:58291/api/Account/GetUserInfo").Result;
                    var response = client.GetAsync("http://newizarzadca.azurewebsites.net/api/Account/GetUserInfo").Result;

                    return response.Content.ReadAsStringAsync().Result;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }
                         
    }
}