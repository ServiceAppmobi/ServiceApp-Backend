using System;
using System.Linq;
using System.Web.Http;
using Microsoft.AspNet.Identity.EntityFramework;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Net;
using RoyalApps.Models;
using RoyalApps.Areas.API.Models;
using Swashbuckle.Swagger.Annotations;
using RoyalApps.Areas.api.Filters;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.API.Repostories;
using RoyalApps.Areas.API;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using RoyalApps.Model;
using RoyalApps.Helpers;
using RoyalApps.Areas.api.Consts;
using NHibernate;
using CreditCardModel = RoyalApps.Areas.api.Models.CreditCardModel;
using System.Net.Http;
using AutoMapper;
using System.Collections.Generic;
using System.Threading.Tasks;
using Facebook;
using System.IdentityModel.Tokens.Jwt;
using System.Configuration;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Owin.Security;
using RoyalApps.Providers;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.api.Helpers;

namespace RoyalApps.Areas.api.Controllers
{
    /// <summary>
    /// AccountController
    /// </summary>
    [Multilanguage]
    [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
    [RoutePrefix("api/Account")]
    public class AccountController : ApiControllerBase
    {
        private readonly IAccountRepository accountRepository;
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IRegisterApiRepository registerApiRepository;
        private readonly ISession session;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeRepository"></param>
        /// <param name="accountRepository"></param>
        /// <param name="homeApiRepository"></param>
        /// <param name="registerApiRepository"></param>
        /// <param name="session"></param>
        public AccountController(IHomeRepository homeRepository, IRegisterApiRepository registerApiRepository,
        IAccountRepository accountRepository, IHomeApiRepository homeApiRepository, ISession session)
            : base(homeRepository)
        {
            this.accountRepository = accountRepository;
            this.homeApiRepository = homeApiRepository;
            this.registerApiRepository = registerApiRepository;
            this.session = session;
        }

        [HttpGet]
        [AllowAnonymous]
        [Route("healthCheck")]
        public IHttpActionResult HealthCheck()
        {
            return Ok("Hello from the other side!");
        }

        /// <summary>
        /// Get user profile
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(UserProfile))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetUserData()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var resultExtend = accountRepository.GetUserData(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(resultExtend, Culture.Name);

            UserProfile result = Mapper.Map<UserProfile>(resultExtend);

            if (result.CreditCard != null)
            {
                int type = 0;
                Int32.TryParse(result.CreditCard.CardType, out type);
                result.CreditCard.CardType = homeApiRepository.RetrieveOptionSet("po_creditcard", "po_type")
                .Options.Where(x => x.Value != null && x.Value.Value == type).Select(x => x.Label.LocalizedLabels[0].Label).FirstOrDefault();
            }

            return Ok(result);
        }
        /// <summary>
        /// Get user profile by phone
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [AllowAnonymous]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(UserProfile))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public async Task<IHttpActionResult> GetUserDataByPhone(string phoneNumber, string smsCode)
        {
            if (!registerApiRepository.CheckVerificationCode(smsCode))
                return BadRequest("Bad SMS code");
            Aspnetuserdetails userDetail = session.Query<Aspnetuserdetails>().FirstOrDefault(x => x.userphone == phoneNumber);
            if (userDetail == null)
                return Ok();

            var userFromDb = await UserManager.FindByNameAsync(userDetail.username);
            if (userFromDb == null)
                return BadRequest("Can't find account for this user");
            if (!string.IsNullOrWhiteSpace(userFromDb.PasswordHash))
                return BadRequest("Account already exists");


            var resultExtend = accountRepository.GetUserData(new Guid(userDetail.useridcrm), Culture);
            TranslateHelper.Translate(resultExtend, Culture.Name);

            UserProfileWithToken result = Mapper.Map<UserProfileWithToken>(resultExtend);

            if (result.CreditCard != null)
            {
                int type = 0;
                Int32.TryParse(result.CreditCard.CardType, out type);
                result.CreditCard.CardType = homeApiRepository.RetrieveOptionSet("po_creditcard", "po_type")
                .Options.Where(x => x.Value != null && x.Value.Value == type).Select(x => x.Label.LocalizedLabels[0].Label).FirstOrDefault();
            }

            TokenResponse tokenResponce;
            try { tokenResponce = await IssueTokenForVerifiedUserAsync(userFromDb); }
            catch { return BadRequest("Can't generate token"); }
            result.AccessToken = tokenResponce.Access_token;
            result.UserName = userDetail.username;

            return Ok(result);
        }


        /// <summary>
        /// Get user e-mails
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<EmailModel>))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetEmails()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var emails = accountRepository.GetEmails(new Guid(userDetail.useridcrm));
            return Ok(emails);
        }

        /// <summary>
        /// Get user apartments
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ApartmentInfo>))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetApartmentsList()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var apartments = accountRepository.GetUserApartmentsList(new Guid(userDetail.useridcrm));
            return Ok(apartments);
        }

        /// <summary>
        /// Get user e-mails
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(object))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetHomeScreenData(string apartmentId)
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            return Ok(accountRepository.GetHomeScreenData(new Guid(userDetail.useridcrm), new Guid(apartmentId), Culture));
        }

        /// <summary>
        /// Get user e-mails
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(object))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetHomeScreenData()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            return Ok(accountRepository.GetHomeScreenData2(new Guid(userDetail.useridcrm), Culture));
        }

        /// <summary>
        /// Update user profile
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult UpdateUserData(UserProfileExtend userProfile)
        {

            string errorCode = UserProfile.IsValid(userProfile);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            var distanceArea = homeApiRepository.RetrieveOptionSet("account", "new_obszardzialalnosci");
            var distanceAreaList = distanceArea.Options.ToList();

            int accountType = 0;
            Int32.TryParse(userProfile.AccountType, out accountType);
            if (accountType == (int)RoyalApps.Areas.api.Models.AccountModel.AccountType.ServiceProvider)
            {

                if (userProfile.CompanyBusinessAreaId == null
                || !distanceArea.Options.ToList().Any(x => x != null && x.Value.ToString() == userProfile.CompanyBusinessAreaId))
                {
                    return BadRequestApiResponse(CommonConsts.E156);
                }

                var services = registerApiRepository.GetAllTypesServices(Culture);
                foreach (var item in userProfile.ProvidedServices)
                {
                    if (!services.Any(x => x.serviceId == item.serviceId))
                    {
                        return BadRequestApiResponse(CommonConsts.E113);
                    }
                }
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var emailExist = session.Query<Aspnetuserdetails>().Any(x => x.useremail == userProfile.Email && x.userid != userDetail.userid);
            if (emailExist)
            {
                return BadRequestApiResponse(CommonConsts.E269);
            }
            double lat = 0,lng = 0;

            var serviceCoordinates = GetCoordinates(userProfile.City, userProfile.Street, userProfile.PostalCode);
            if (serviceCoordinates.results.Count() > 0)
            {
                lat = serviceCoordinates.results[0].geometry.location.lat;
                lng = serviceCoordinates.results[0].geometry.location.lng;
                var countryCode = serviceCoordinates.results[0].address_components.Where(x => x.types.Contains("country"))
                 .Select(x => x.short_name).FirstOrDefault();
                userProfile.Culture = countryCode;

                var country = registerApiRepository.GetCountries()
                    .FirstOrDefault(x => string.Equals(x.countryCode, countryCode, StringComparison.OrdinalIgnoreCase));
                if (country == null || string.IsNullOrWhiteSpace(country.areaCode))
                    return BadRequestApiResponse(CommonConsts.E083);

                userProfile.Phone = PhoneNumberHelper.Normalize(userProfile.Phone, country.areaCode);
            }
            else
            {
                return BadRequestApiResponse(CommonConsts.E167);
            }

            var phoneExist = session.Query<Aspnetuserdetails>().Any(x => x.userphone == userProfile.Phone && x.userid != userDetail.userid);
            if (phoneExist)
                return BadRequestApiResponse("Phone already exists");

            var result = accountRepository.UpdateUserData(userProfile, new Guid(userDetail.useridcrm), Culture, lat, lng);

            if (result.IsSuccess)
            {
                using (var tran = session.BeginTransaction())
                {
                    var aspNetUser = session.Query<Aspnetusers>().Where(x => x.username == userDetail.username).FirstOrDefault();
                    Aspnetuserdetails aspNetUserDetails = session.Query<Aspnetuserdetails>().Where(x => x.userid == aspNetUser.id).FirstOrDefault();
                    aspNetUserDetails.useremail = userProfile.Email;
                    aspNetUserDetails.userphone = userProfile.Phone;
                    session.SaveOrUpdate(aspNetUserDetails);
                    tran.Commit();
                }

                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
            }
        }

        /// <summary>
        /// Change password
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPut]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.NotFound)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public async Task<IHttpActionResult> ChangePassword(ChangePasswordRequest request)
        {
            string errorCode = ChangePasswordRequest.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            homeApiRepository.LoggedUserDetails(UserId);
            var user = await UserManager.FindByIdAsync(UserId);
            var result = await UserManager.CheckPasswordAsync(user, request.CurrentPassword);
            if (!result && string.IsNullOrEmpty(request.CurrentPassword))
            {
                if (await UserManager.HasPasswordAsync(UserId))
                {
                    return BadRequestApiResponse(CommonConsts.E297);
                }
                else
                {
                    await UserManager.AddPasswordAsync(UserId, request.NewPassword);
                    return StatusCode(HttpStatusCode.NoContent);
                }
            }
            if (!result)
            {
                return BadRequestApiResponse(CommonConsts.E297);
            }

            await UserManager.RemovePasswordAsync(UserId);
            await UserManager.AddPasswordAsync(UserId, request.NewPassword);
            return StatusCode(HttpStatusCode.NoContent);
        }

        /// <summary>
        /// Reset password
        /// </summary>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult PasswordReset(PasswordResetRequest request)
        {
            string errorCode = PasswordResetRequest.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails user;
            if (string.IsNullOrWhiteSpace(request.Email))
                user = session.Query<Aspnetuserdetails>().FirstOrDefault(x => x.username == request.Login);
            else
                user = session.Query<Aspnetuserdetails>().FirstOrDefault(x => x.useremail.ToLower() == request.Email.ToLower());

            if (user == null)
            {
                return BadRequestApiResponse(CommonConsts.E270);
            }

            if (user.useremail == null)
            {
                return BadRequestApiResponse(CommonConsts.E271);
            }

            ApplicationDbContext context = new ApplicationDbContext();
            UserStore<ApplicationUser> store = new UserStore<ApplicationUser>(context);
            string newPassword = RandomString(10);
            string hashedNewPassword = UserManager.PasswordHasher.HashPassword(newPassword);
            ApplicationUser cUser = store.FindByIdAsync(user.userid).Result;
            store.SetPasswordHashAsync(cUser, hashedNewPassword);
            store.UpdateAsync(cUser);

            var result = accountRepository.PasswordReset(user.username, user.useremail, newPassword, Culture);

            if (result.IsSuccess)
            {
                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
            }
        }

        /// <summary>
        /// Get Auth Token
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [AllowAnonymous]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public async Task<IHttpActionResult> Token(TokenRequest request)
        {
            string errorCode = TokenRequest.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            ApplicationUser userFromDb;
            if (string.IsNullOrWhiteSpace(request.UserName))
            {
                var userDetails = session.Query<Aspnetuserdetails>().FirstOrDefault(ud => ud.useremail == request.Email);
                if (userDetails == null )
                    return BadRequestApiResponse(CommonConsts.E214);
                userFromDb = await UserManager.FindByIdAsync(userDetails.userid);
            }
            else
            {
                userFromDb = await UserManager.FindByNameAsync(request.UserName);
            }
            if (userFromDb == null)
                return BadRequestApiResponse(CommonConsts.E214);

            //if (!string.IsNullOrEmpty(request.Password) && !accountRepository.IsEmailConfirmed(userFromDb.Id))
            //    return BadRequestApiResponse(CommonConsts.E504);

            if (string.IsNullOrWhiteSpace(request.UserName))
                request.UserName = userFromDb.UserName;
            var response = await GetTokenResponse(request);
            string resultJSON = response.Content.ReadAsStringAsync().Result;
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var result = JsonConvert.DeserializeObject<TokenErrorResponse>(resultJSON);
                return BadRequestApiResponse(result.Error);
            }

            return response.StatusCode == HttpStatusCode.OK
                ? Ok(JsonConvert.DeserializeObject<TokenResponse>(resultJSON))
                : (IHttpActionResult)BadRequestApiResponse(CommonConsts.E500);
        }
        /// <summary>
        /// Get Auth Token for Apple authentication
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [AllowAnonymous]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public async Task<IHttpActionResult> AppleLogin([FromBody] string userToken)
        {
            if (string.IsNullOrWhiteSpace(userToken))
                return BadRequest();

            // Verify signature (Apple JWKS), issuer, audience and lifetime.
            // Never trust claims from an unverified JWT.
            ClaimsPrincipal principal;
            try { principal = await ValidateAppleIdentityTokenAsync(userToken.Trim()); }
            catch { return BadRequestApiResponse(CommonConsts.E608); }
            if (principal == null)
                return BadRequestApiResponse(CommonConsts.E608);

            string ClaimValue(string type)
            {
                // JwtSecurityTokenHandler may map standard claims to
                // ClaimTypes URIs; accept either form.
                var mapped = type == "email" ? ClaimTypes.Email
                    : type == "given_name" ? ClaimTypes.GivenName
                    : type == "family_name" ? ClaimTypes.Surname
                    : null;
                var c = principal.Claims.FirstOrDefault(
                    x => x.Type == type || (mapped != null && x.Type == mapped));
                return c != null ? c.Value : null;
            }

            var emailVerified = ClaimValue("email_verified");
            if (string.Equals(emailVerified, "false", StringComparison.OrdinalIgnoreCase))
                return BadRequestApiResponse(CommonConsts.E608);

            var userEmail = ClaimValue("email");
            if (string.IsNullOrWhiteSpace(userEmail))
                return BadRequestApiResponse(CommonConsts.E608);

            var userDetails = session.Query<Aspnetuserdetails>().SingleOrDefault(ud => ud.useremail == userEmail);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E214);

            var userFromDb = await UserManager.FindByNameAsync(userDetails.username);
            if (userFromDb == null)
                return BadRequestApiResponse(CommonConsts.E612);

            try
            {
                var token = await IssueTokenForVerifiedUserAsync(userFromDb);
                return Ok(AddSocialProfile(token, userEmail,
                    ClaimValue("given_name"), ClaimValue("family_name"),
                    ClaimValue("picture"), ClaimValue("locale")));
            }
            catch { return BadRequestApiResponse(CommonConsts.E500); }
        }
        /// <summary>
        /// Get Auth Token for Google authentication
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [AllowAnonymous]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public async Task<IHttpActionResult> GoogleLogin([FromBody]string userToken)
        {
            if (string.IsNullOrWhiteSpace(userToken))
                return BadRequest();

            HttpClient httpClient = new HttpClient();

            // tokeninfo validates signature/expiry with Google; we must
            // still check the token was issued for THIS app (aud), by
            // Google (iss), and that the e-mail is verified.
            HttpResponseMessage googleResponse = await httpClient.GetAsync(
                "https://oauth2.googleapis.com/tokeninfo?id_token=" + Uri.EscapeDataString(userToken.Trim())
            );

            if (!(googleResponse.StatusCode == HttpStatusCode.OK))
                return BadRequestApiResponse(CommonConsts.E510);

            JObject userInfo = JObject.Parse(await googleResponse.Content.ReadAsStringAsync());

            var issuer = userInfo["iss"]?.Value<string>();
            if (issuer != "accounts.google.com" && issuer != "https://accounts.google.com")
                return BadRequestApiResponse(CommonConsts.E510);

            var audience = userInfo["aud"]?.Value<string>();
            if (string.IsNullOrWhiteSpace(audience)
                || !ConfiguredAudiences("GoogleAudience", "GoogleAppId")
                    .Any(a => string.Equals(a, audience, StringComparison.Ordinal)))
                return BadRequestApiResponse(CommonConsts.E510);

            var emailVerified = userInfo["email_verified"]?.ToString();
            if (!string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase))
                return BadRequestApiResponse(CommonConsts.E510);

            long exp;
            if (long.TryParse(userInfo["exp"]?.ToString(), out exp)
                && DateTimeOffset.FromUnixTimeSeconds(exp) <= DateTimeOffset.UtcNow)
                return BadRequestApiResponse(CommonConsts.E510);

            var userEmail = userInfo["email"]?.Value<string>();
            if (string.IsNullOrWhiteSpace(userEmail))
                return BadRequestApiResponse(CommonConsts.E608);

            var userDetails = session.Query<Aspnetuserdetails>().SingleOrDefault(ud => ud.useremail == userEmail);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E214);

            var userFromDb = await UserManager.FindByNameAsync(userDetails.username);
            if (userFromDb == null)
                return BadRequest("Can't find account for this user");

            try
            {
                var token = await IssueTokenForVerifiedUserAsync(userFromDb);
                return Ok(AddSocialProfile(token, userEmail,
                    userInfo["given_name"]?.Value<string>(), userInfo["family_name"]?.Value<string>(),
                    userInfo["picture"]?.Value<string>(), userInfo["locale"]?.Value<string>()));
            }
            catch { return BadRequestApiResponse(CommonConsts.E500); }
        }

        /// <summary>
        /// Get Auth Token for Facebook authentication
        /// </summary>
        /// <returns></returns>
        [HttpPost]
        [AllowAnonymous]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public async Task<IHttpActionResult> FacebookLogin([FromBody] string userToken)
        {
            if (string.IsNullOrWhiteSpace(userToken))
                return BadRequest();
            userToken = userToken.Trim();

            // Verify the token was issued for one of our Facebook apps and
            // is still valid (debug_token with the app access token), not
            // merely that /me answers for some other app's token.
            if (!await IsFacebookTokenForOurAppAsync(userToken))
                return BadRequestApiResponse(CommonConsts.E610);

            FacebookClient fbClient = new FacebookClient { AccessToken = userToken };

            dynamic userAccessTokenValidationResponse;
            try { userAccessTokenValidationResponse = fbClient.Get("/me?fields=email,first_name,last_name,locale,picture.type(large)");}
            catch { return BadRequestApiResponse(CommonConsts.E610);}

            string userEmail = userAccessTokenValidationResponse.email;
            if (string.IsNullOrWhiteSpace(userEmail))
                return BadRequestApiResponse(CommonConsts.E608);

            var userDetails = session.Query<Aspnetuserdetails>().SingleOrDefault(ud => ud.useremail == userEmail);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E214);

            var userFromDb = await UserManager.FindByNameAsync(userDetails.username);
            if (userFromDb == null)
                return BadRequest("Can't find account for this user");

            try
            {
                var token = await IssueTokenForVerifiedUserAsync(userFromDb);
                return Ok(AddSocialProfile(token, userEmail,
                    (string)userAccessTokenValidationResponse.first_name,
                    (string)userAccessTokenValidationResponse.last_name,
                    (string)(userAccessTokenValidationResponse.picture?.data?.url),
                    (string)userAccessTokenValidationResponse.locale));
            }
            catch { return BadRequestApiResponse(CommonConsts.E500); }
        }


        // Issue an OAuth bearer token server-side AFTER an external proof
        // (Apple/Google/Facebook token, SMS code) has been verified. This
        // replaces the old empty-password grant through /Token, which any
        // unauthenticated caller could abuse with only a login/e-mail.
        private async Task<TokenResponse> IssueTokenForVerifiedUserAsync(ApplicationUser user)
        {
            var identity = await UserManager.CreateIdentityAsync(
                user, Startup.OAuthOptions.AuthenticationType);

            var homeRepository = (IHomeRepository)GlobalConfiguration.Configuration
                .DependencyResolver.GetService(typeof(IHomeRepository));
            var accountModel = homeRepository.GetUserCrmAccountType(user.UserName);
            if (accountModel.id.HasValue)
                identity.AddClaim(new Claim("Role", accountModel.id.Value.ToString()));

            var properties = ApplicationOAuthProvider.CreateProperties(user.UserName, accountModel);
            var issued = DateTimeOffset.UtcNow;
            var expires = issued.Add(Startup.OAuthOptions.AccessTokenExpireTimeSpan);
            properties.IssuedUtc = issued;
            properties.ExpiresUtc = expires;

            var ticket = new AuthenticationTicket(identity, properties);
            var accessToken = Startup.OAuthOptions.AccessTokenFormat.Protect(ticket);

            return new TokenResponse
            {
                Access_token = accessToken,
                Token_type = "bearer",
                Expires_in = ((int)Startup.OAuthOptions.AccessTokenExpireTimeSpan.TotalSeconds).ToString(),
                UserName = user.UserName,
                AccountTypeId = accountModel.id.HasValue ? accountModel.id.ToString() : string.Empty,
                Issued = issued.ToString("R"),
                Expires = expires.ToString("R")
            };
        }

        private static bool IsConfigPlaceholder(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                || value.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0
                || value.Trim().StartsWith("__", StringComparison.Ordinal);
        }

        // Comma-separated audience list from the first named appSetting,
        // falling back to the second (single value). Placeholders ignored.
        private static List<string> ConfiguredAudiences(string listKey, string singleKey)
        {
            var result = new List<string>();
            foreach (var key in new[] { listKey, singleKey })
            {
                if (string.IsNullOrWhiteSpace(key)) continue;
                var value = ConfigurationManager.AppSettings[key];
                if (IsConfigPlaceholder(value)) continue;
                result.AddRange(value.Split(',')
                    .Select(v => v.Trim())
                    .Where(v => v.Length > 0));
            }
            return result;
        }

        private static List<KeyValuePair<string, string>> _appleKeysCache;
        private static DateTime _appleKeysCacheUtc = DateTime.MinValue;
        private static readonly object _appleKeysLock = new object();

        private static byte[] Base64UrlDecode(string value)
        {
            var s = value.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }

        private static async Task<List<SecurityKey>> GetAppleSigningKeysAsync(string kid)
        {
            List<KeyValuePair<string, string>> cached;
            lock (_appleKeysLock)
            {
                cached = (DateTime.UtcNow - _appleKeysCacheUtc < TimeSpan.FromHours(12))
                    ? _appleKeysCache : null;
            }
            if (cached == null || !cached.Any(k => k.Key == kid))
            {
                using (var http = new HttpClient())
                {
                    var json = await http.GetStringAsync("https://appleid.apple.com/auth/keys");
                    var keys = JObject.Parse(json)["keys"] as JArray;
                    var fetched = new List<KeyValuePair<string, string>>();
                    if (keys != null)
                    {
                        foreach (var k in keys)
                            fetched.Add(new KeyValuePair<string, string>(
                                (string)k["kid"], k.ToString(Formatting.None)));
                    }
                    lock (_appleKeysLock)
                    {
                        _appleKeysCache = fetched;
                        _appleKeysCacheUtc = DateTime.UtcNow;
                        cached = fetched;
                    }
                }
            }

            var result = new List<SecurityKey>();
            foreach (var entry in cached.Where(k => k.Key == kid))
            {
                var jwk = JObject.Parse(entry.Value);
                result.Add(new RsaSecurityKey(new RSAParameters
                {
                    Modulus = Base64UrlDecode((string)jwk["n"]),
                    Exponent = Base64UrlDecode((string)jwk["e"])
                }) { KeyId = entry.Key });
            }
            return result;
        }

        private static async Task<ClaimsPrincipal> ValidateAppleIdentityTokenAsync(string userToken)
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(userToken);
            if (!string.Equals(jwt.Header.Alg, SecurityAlgorithms.RsaSha256, StringComparison.Ordinal))
                return null;

            var signingKeys = await GetAppleSigningKeysAsync(jwt.Header.Kid);
            if (signingKeys.Count == 0) return null;

            var audiences = ConfiguredAudiences("AppleAudience", null);
            if (audiences.Count == 0) audiences.Add("com.izarzadca.bepro");

            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = "https://appleid.apple.com",
                ValidateAudience = true,
                ValidAudiences = audiences,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKeys = signingKeys,
                ClockSkew = TimeSpan.FromMinutes(2)
            };

            SecurityToken validated;
            return handler.ValidateToken(userToken, parameters, out validated);
        }

        private static async Task<bool> IsFacebookTokenForOurAppAsync(string userToken)
        {
            // Known app pairs: mobile (FacebookAppId/FacebookSecret) and the
            // legacy web app (FacebookWebAppId/FacebookWebAppSecret, set on
            // the server only). Accept only a token debug_token confirms as
            // valid AND issued for that same app.
            var pairs = new[]
            {
                new[] { ConfigurationManager.AppSettings["FacebookAppId"],
                        ConfigurationManager.AppSettings["FacebookSecret"] },
                new[] { ConfigurationManager.AppSettings["FacebookWebAppId"],
                        ConfigurationManager.AppSettings["FacebookWebAppSecret"] }
            };

            using (var http = new HttpClient())
            {
                foreach (var pair in pairs)
                {
                    var appId = pair[0];
                    var appSecret = pair[1];
                    if (IsConfigPlaceholder(appId) || IsConfigPlaceholder(appSecret))
                        continue;

                    var url = "https://graph.facebook.com/debug_token?input_token="
                        + Uri.EscapeDataString(userToken)
                        + "&access_token=" + Uri.EscapeDataString(appId.Trim() + "|" + appSecret.Trim());
                    try
                    {
                        var response = await http.GetAsync(url);
                        if (!response.IsSuccessStatusCode) continue;
                        var data = JObject.Parse(await response.Content.ReadAsStringAsync())["data"] as JObject;
                        if (data == null) continue;
                        var isValid = data["is_valid"] != null && (bool)data["is_valid"];
                        var tokenAppId = (string)data["app_id"];
                        if (!isValid || !string.Equals(tokenAppId, appId.Trim(), StringComparison.Ordinal))
                            continue;
                        var expiresAt = data["expires_at"] != null ? (long)data["expires_at"] : 0;
                        if (expiresAt > 0
                            && DateTimeOffset.FromUnixTimeSeconds(expiresAt) <= DateTimeOffset.UtcNow)
                            continue;
                        return true;
                    }
                    catch { /* try next configured app */ }
                }
            }
            return false;
        }

        private TokenResponse AddSocialProfile(TokenResponse response, string email, string firstName,
            string lastName, string profileImage, string locale)
        {
            if (response == null)
                return null;

            response.FirstName = firstName;
            response.LastName = lastName;
            response.Email = email;
            response.ProfileImage = profileImage;
            response.Locale = locale;
            return response;
        }

        /// <summary>
        /// Register credit card
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [ApiAuthorize]
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult CreditCard(CreditCardModel.CreditCard request)
        {
            string errorCode = CreditCardModel.CreditCard.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            var creditCardsTypes = homeApiRepository.RetrieveOptionSet("po_creditcard", "po_type")
               .Options.Select(x => x.Value.Value).ToList();

            if (!creditCardsTypes.Any(x => x == request.Type))
            {
                string availableValues = string.Join(", ", creditCardsTypes);
                return Content(HttpStatusCode.BadRequest,
                new ErrorMessage
                {
                    Code = CommonConsts.E290,
                    Message = string.Format(ErrorCodeResources.GetString($"E{CommonConsts.E290}", Culture), availableValues)
                });
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);

            var result = accountRepository.RegisterCreditCard(request, new Guid(userDetail.useridcrm), Culture);

            if (result.IsSuccess)
            {
                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return Content(HttpStatusCode.BadRequest, result.ErrorMessage);
            }
        }

        [HttpDelete]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [Route("deleteContact")]
        public IHttpActionResult DeleteContact()
        {
            var crmId = session.Query<Aspnetuserdetails>().FirstOrDefault(d => d.userid == UserId)?.useridcrm;
            if (!Guid.TryParse(crmId, out var contactId))
                return BadRequestApiResponse(CommonConsts.E518);

            ResponseModel response = accountRepository.DeleteContact(contactId);

            if (response.status == CommonConsts.ERROR)
                return BadRequestApiResponse(response.code);
            else
                return Ok();
        }

        /// <summary>
        /// Delete registered credit card
        /// </summary>
        /// <returns></returns>
        [HttpDelete]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.NotFound)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        public IHttpActionResult CreditCard()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = accountRepository.DeleteCreditCard(new Guid(userDetail.useridcrm));
            if (result)
            {
                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return NotFound();
            }
        }


        /// <summary>
        /// Upload user photo
        /// </summary>
        /// <param name="id"></param>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [Route("contacts/image/upload")]
        public IHttpActionResult UploadUserPhoto([FromBody] UploadUserPhoto request)
        {
            var userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var errorCode = request.IsValid();
            if (!string.IsNullOrEmpty(errorCode))
                return BadRequestApiResponse(errorCode);
           
            
            var response = accountRepository.UploadUserPhoto(new Guid(userDetail.useridcrm), request);
            if (response.status == CommonConsts.ERROR)
                return BadRequestApiResponse(response.code);
            return Ok(true);
        }
        
        /// <summary>
        /// Delete user photo
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        [HttpDelete]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [Route("contacts/image/delete")]
        public IHttpActionResult DeleteUserPhoto()
        {
            var userDetail = homeApiRepository.LoggedUserDetails(UserId);

            var response = accountRepository.DeleteUserPhoto(new Guid(userDetail.useridcrm));
            if (response.status == CommonConsts.ERROR)
                return BadRequestApiResponse(response.code);
            return Ok();
        }



        /// <summary>
        /// Get value from the field Service Enabled
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [Route("contact/serviceEnabled")]
        public IHttpActionResult GetServiceEnabled()        
        {
            var userDetails = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E515);

            var entity = accountRepository.GetServiceEnableValue(new Guid(userDetails.useridcrm));
            return Ok(entity);
        }



        [HttpPost]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(String))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [Route("add")]
        public IHttpActionResult AddUserToStripe()
        {
            var userDetails = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E515);
            
            var response = accountRepository.AddUser(userDetails);
            if (response.status == CommonConsts.ERROR)
                return BadRequestApiResponse(response.code);

            return Ok(response.data);
        }




        [HttpGet]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public IHttpActionResult TokenTest()
        {
            return Ok(true);
        }

        #region Helpers

        private static Random random = new Random((int)DateTime.Now.Ticks);

        private string RandomString(int size)
        {
            StringBuilder builder = new StringBuilder();
            char ch;
            for (int i = 0; i < size; i++)
            {
                ch = Convert.ToChar(Convert.ToInt32(Math.Floor(26 * random.NextDouble() + 65)));
                builder.Append(ch);
            }

            return builder.ToString();
        }

        #endregion
    }
}