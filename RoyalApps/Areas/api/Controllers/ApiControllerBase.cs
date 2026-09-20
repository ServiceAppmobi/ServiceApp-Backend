using System;
using System.Net.Http;
using System.Reflection;
using System.Resources;
using System.Web.Http;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.Owin.Security;
using Microsoft.Owin.Security.OAuth;
using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Models;
using RoyalApps.Repostories;
using System.Globalization;
using System.Web.Http.Results;
using System.Net;
using RoyalApps.Areas.api.Models.ServiceModel;
using Newtonsoft.Json;
using RoyalApps.Areas.api.Models.AccountModel;
using System.Text;
using System.Web;
using System.Collections.Generic;
using System.Web.Hosting;
using RoyalApps.Areas.api.Consts;
using System.IO;
using System.Linq;
using System.Configuration;
using NLog;
using System.Threading.Tasks;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// ApiControllerBase
    /// </summary>
    public class ApiControllerBase : ApiController
    {
        private static Logger logger = LogManager.GetCurrentClassLogger();
        /// <summary>
        /// Application global resources
        /// </summary>
        protected ResourceManager Resources = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        /// <summary>
        /// Home repository
        /// </summary>
        protected IHomeRepository HomeRepository { get; }

        /// <summary>
        /// User manager
        /// </summary>
        protected UserManager<ApplicationUser> UserManager { get; private set; }

        /// <summary>
        /// Error code resources
        /// </summary>
        protected ResourceManager ErrorCodeResources = new ResourceManager("Resources.ErrorCodesResource", Assembly.Load("app_globalresources"));

        /// <summary>
        /// User id from Identity
        /// </summary>
        protected string UserId
        {
            get { return User.Identity.GetUserId() == null ? string.Empty : User.Identity.GetUserId(); }
        }

        /// <summary>
        /// CultureIfo from request HttpHeader
        /// </summary>
        public CultureInfo Culture { get; set; }

        /// <summary>
        /// Google API KEY
        /// </summary>
        protected string GoogleAPIkey { get; }

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeRepository"></param>
        public ApiControllerBase(IHomeRepository homeRepository)
        {
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
            HomeRepository = homeRepository;
            GoogleAPIkey = ConfigurationManager.AppSettings["GoogleAPIkey"];
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                Resources = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
                ErrorCodeResources = new ResourceManager("Resources.ErrorCodesResource_" + cultureName, Assembly.Load("app_globalresources"));
            }
        }

        /// <summary>
        /// Metoda prywatna do sprawdzenia czy u¿ytwkonika jest autoryzowany
        /// </summary>
        /// <remarks>obsolete - use [Authorize]</remarks>
        /// <param name="req">request</param>
        /// <returns>AuthorizationUser</returns>
        protected AuthorizationUser TokenIsValid(HttpRequestMessage req)
        {
            try
            {
                IAuthenticationManager authMgr = req.GetOwinContext().Authentication;
                var aresult = authMgr.AuthenticateAsync(OAuthDefaults.AuthenticationType).Result;

                AuthorizationUser authorizationUser = new AuthorizationUser
                {
                    userStatus = "OK",
                    userName = aresult.Identity.GetUserName(),
                    userId = aresult.Identity.GetUserId()
                };

                // autoryzujemy u¿ytkownika jeœli Token jest poprawny
                if (aresult.Identity != null)
                {
                    return authorizationUser;
                }

                return null;
            }
            catch (Exception)
            {

                return null;
            }
        }

        /// TODO: to remove
        /// <summary>
        /// Sprawdzamy czy zalogowany u¿ytkownik jest Adminem
        /// </summary>
        /// <param name="userDetail">Szczegó³y zalogowanego u¿ytkownika</param>
        /// <returns></returns>
        protected bool CheckIsAdmin(Aspnetuserdetails userDetail)
        {
            try
            {
                // sprawdzenie czy u¿ytkownik mo¿e byæ administratorem
                bool IsUserAdmin = false;
                bool CanUserBeTenant = HomeRepository.CheckIfUserIsTenant(userDetail.useridcrm);
                bool CanUserBeAdmin = HomeRepository.IsUserAdmin(userDetail.userid);

                // jest adminem
                if (CanUserBeTenant == false && CanUserBeAdmin == true)
                    IsUserAdmin = true;

                // jestem lokatorem
                if (CanUserBeTenant == true)
                    IsUserAdmin = false;

                return IsUserAdmin;
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Sprawdzamy czy zalogowany u¿ytkownik jest Adminem
        /// </summary>
        /// <param name="userDetail">Szczegó³y zalogowanego u¿ytkownika</param>
        /// <param name="switchProfil">czy przelogujemy usera na admina</param>
        /// <returns></returns>
        protected bool CheckIsAdmin(Aspnetuserdetails userDetail, bool switchAdmin)
        {
            try
            {
                // sprawdzenie czy u¿ytkownik mo¿e byæ administratorem
                bool IsUserAdmin = false;
                bool CanUserBeTenant = HomeRepository.CheckIfUserIsTenant(userDetail.useridcrm);
                bool CanUserBeAdmin = HomeRepository.IsUserAdmin(userDetail.userid);

                if (switchAdmin)
                {
                    // jest adminem
                    if (CanUserBeAdmin == true)
                        IsUserAdmin = true;
                }
                else
                {
                    // jestem lokatorem
                    if (CanUserBeTenant == true)
                        IsUserAdmin = false;
                }

                return IsUserAdmin;
            }
            catch (Exception Ex)
            {
                throw Ex;
            }
        }

        /// <summary>
        /// Pobieramy dostêpny pakiet dla zalogowanego u¿ytkownika
        /// </summary>
        /// <param name="userDetail">Szczegó³y zalogowanego u¿ytkownika</param>
        /// <param name="switchAdmin">czy przelogujemy usera na admina</param>
        /// <returns></returns>
        protected DateTime GetUserPackageNarrow(Aspnetuserdetails userDetail, bool switchAdmin = false)
        {
            try
            {
                // sprawdzamy czy user jest adminem
                bool IsUserAdmin = CheckIsAdmin(userDetail, switchAdmin);

                // pobranie dostêpnego pakietu dla konta
                string UserPanel = HomeRepository.SetUserPanel(userDetail, IsUserAdmin);
                var userPackageNarrow = HomeRepository.GetPackageNarrow(UserPanel);

                return userPackageNarrow;

            }
            catch (Exception Ex)
            {
                throw Ex;
            }
        }

        /// <summary>
        /// Bad request API response with ErrorMessage content
        /// </summary>
        /// <param name="errorCode"></param>
        /// <returns></returns>
        protected NegotiatedContentResult<ErrorMessage> BadRequestApiResponse(string errorCode)
        {
            var message = ErrorCodeResources.GetString($"E{errorCode}", Culture);
            if (string.IsNullOrEmpty(message))
            {
                message = errorCode;
            }
            return Content(HttpStatusCode.BadRequest,
                new ErrorMessage
                {
                    Code = errorCode,
                    Message = message
                });
        }

        /// <summary>
        /// Get coordinates from address
        /// </summary>
        /// <param name="city"></param>
        /// <param name="street"></param>
        /// <param name="postalCode"></param>
        /// <returns></returns>
        protected GoogleCoordinateModel GetCoordinates(string city, string street, string postalCode)
        {
            var urlCoordinates = $"https://maps.googleapis.com/maps/api/geocode/json?key={GoogleAPIkey}&address={city},{street},{postalCode}";
            return GetCoordinates(urlCoordinates);
        }

        /// <summary>
        /// Get coordinates using lat, lng
        /// </summary>
        /// <param name="lat"></param>
        /// <param name="lng"></param>
        /// <returns></returns>
        protected GoogleCoordinateModel GetCoordinates(string lat, string lng)
        {
            var urlCoordinates = $"https://maps.googleapis.com/maps/api/geocode/json?key={GoogleAPIkey}&latlng={lat},{lng}";
            return GetCoordinates(urlCoordinates);
        }

        /// <summary>
        /// Get token response
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        protected async Task<HttpResponseMessage> GetTokenResponse(TokenRequest request)
        {
            string baseUrl = Request.RequestUri.Port > 0
                ? string.Format($"{Request.RequestUri.Scheme}://{Request.RequestUri.Host + ":" + Request.RequestUri.Port}/Token")
                : string.Format($"{Request.RequestUri.Scheme}://{Request.RequestUri.Host}/Token");

            HttpClient client = new HttpClient { BaseAddress = new Uri(baseUrl) };
            HttpResponseMessage response = await
                client.PostAsync("Token",
                new StringContent(string.Format("grant_type=password&username={0}&password={1}",
                    HttpUtility.UrlEncode(request.UserName),
                    HttpUtility.UrlEncode(request.Password)), Encoding.UTF8,
                    "application/x-www-form-urlencoded"));

            return response;
        }

        /// <summary>
        /// Get photos
        /// </summary>
        /// <param name="serviceId"></param>
        /// <returns></returns>
        protected List<string> GetPhotos(Guid serviceId)
        {
            string subPath = $"{CommonConsts.ServicesPhotosPath}/{serviceId}";
            string serverPath = HostingEnvironment.MapPath(subPath);

            bool exists = Directory.Exists(serverPath);

            if (!exists)
                return null;

            var files = Directory.GetFiles(serverPath, "*.jpg", SearchOption.TopDirectoryOnly).ToList();

            if (files.Any())
                return files.Select(x => $"{subPath}/{Path.GetFileName(x)}").ToList();

            return null;
        }

        /// <summary>
        /// SavePhotos
        /// </summary>
        /// <param name="photos"></param>
        /// <param name="entityId"></param>
        protected void SavePhotos(List<string> photos, string entityId)
        {
            if (photos != null && photos.Count > 0)
            {
                string subPath = $"{CommonConsts.ServicesPhotosPath}/{entityId}";
                string serverPath = HostingEnvironment.MapPath(subPath);

                if (!Directory.Exists(serverPath))
                    Directory.CreateDirectory(serverPath);

                foreach (var item in photos)
                {
                    var bytes = Convert.FromBase64String(item);
                    using (var imageFile = new FileStream($"{serverPath}\\{Guid.NewGuid()}.jpg", FileMode.Create))
                    {
                        imageFile.Write(bytes, 0, bytes.Length);
                        imageFile.Flush();
                    }
                }
            }
        }


        private GoogleCoordinateModel GetCoordinates(string urlCoordinates)
        {
            var googleApiRequest = new HttpRequestMessage(HttpMethod.Post, urlCoordinates);
            var client = new HttpClient();
            var googleApiResult = client.SendAsync(googleApiRequest);
            var response = googleApiResult.Result.Content.ReadAsStringAsync().Result;
            return JsonConvert.DeserializeObject<GoogleCoordinateModel>(response);
        }
    }
}