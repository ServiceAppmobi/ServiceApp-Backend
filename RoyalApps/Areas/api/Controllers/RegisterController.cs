using Microsoft.AspNet.Identity;
using NHibernate;
using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Areas.API.Repostories;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using Xrm;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Consts;
using Swashbuckle.Swagger.Annotations;
using NHibernate.Linq;
using RoyalApps.Areas.api.Filters;
using RoyalApps.Areas.api.Models.AccountModel;
using Newtonsoft.Json;
using System.Threading.Tasks;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// RegisterController
    /// </summary>
    [Multilanguage]
    [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
    [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
    [AllowAnonymous]
    public class RegisterController : ApiControllerBase
    {
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IRegisterApiRepository registerApiRepository;
        private readonly ISession session;

        /// <summary>
        /// Parameterized constructor for Ioc
        /// </summary>
        /// <param name="session"></param>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="registerApiRepository"></param>
        public RegisterController(ISession session, IHomeApiRepository homeApiRepository,
            IHomeRepository homeRepository, IRegisterApiRepository registerApiRepository) : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.registerApiRepository = registerApiRepository;
            this.session = session;
        }

        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public IHttpActionResult RegisterCustomerInSql(RegisterModel request)
        {
            var result = registerApiRepository.RegisterCustomerInSqlRepo(request);

            if (result.status == CommonConsts.ERROR)
            {
                return BadRequestApiResponse(result.code);
            }

            //var response = GetTokenResponse(new TokenRequest { UserName = request.login, Password = request.password });
            //string resultJSON = response.Content.ReadAsStringAsync().Result;
            //var responseResult = JsonConvert.DeserializeObject<TokenResponse>(resultJSON);

            return Ok(result.message);
        }
        /// <summary>
        /// Rejestracja użytkownika
        /// </summary>
        /// <param name="request">request</param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public async Task<IHttpActionResult> RegisterCustomer(RegisterModel request)
        {
            string errorCode = RegisterModel.IsRegisterModelValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var emailExist = session.Query<Aspnetuserdetails>().Where(x => x.useremail == request.Email).Any();
            if (emailExist)
            {
                return BadRequestApiResponse(CommonConsts.E269);
            }

            var existingUser = await UserManager.FindByNameAsync(request.login);
            if (existingUser != null)
            {
                return BadRequestApiResponse(CommonConsts.E031);
            }

            var cultures = homeApiRepository.RetrieveOptionSet("contact", "new_jezyk");
            var cultureList = cultures.Options.ToList();

            var newCulture = cultureList.Where(x => x.Label.LocalizedLabels[0].Label.ToUpper() == Culture.ToString().ToUpper().Substring(0, 2))
                .Select(x => x.Value).FirstOrDefault();
            if (newCulture == null)
            {
                return BadRequestApiResponse(CommonConsts.E072);
            }

            request.countryCode = newCulture.ToString();

            if (!(request.lat.HasValue && request.lng.HasValue) && (request.city.Length > 0 && request.street.Length > 0 && request.postalCode.Length > 0))
            {
                var serviceCoordinates = GetCoordinates(request.city, request.street, request.postalCode);
                if (serviceCoordinates.results.Count() > 0)
                {
                    request.lat = serviceCoordinates.results[0].geometry.location.lat;
                    request.lng = serviceCoordinates.results[0].geometry.location.lng;
                    var countryCode = serviceCoordinates.results[0].address_components.Where(x => x.types.Contains("country"))
                        .Select(x => x.short_name).FirstOrDefault();
                    request.culture = countryCode;
                }
                else
                {
                    return BadRequestApiResponse(CommonConsts.E167);
                }
            }

            var result = registerApiRepository.RegisterCustomer(request);

            if (result.status == CommonConsts.ERROR)
            {
                return BadRequestApiResponse(result.code);
            }

            await ServiceAppNewRelic.RecordAsync("sign_up", ServiceAppNewRelic.ReadCampaignAttributes(Request));

            var response = await GetTokenResponse(new TokenRequest { UserName = request.login, Password = request.password });
            string resultJSON = response.Content.ReadAsStringAsync().Result;
            var responseResult = JsonConvert.DeserializeObject<TokenResponse>(resultJSON);

            return Ok(responseResult);
        }

        /// <summary>
        /// Rejestracja wykonawcy
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(TokenResponse))]
        public async Task<IHttpActionResult> RegisterServiceProvider(RegisterServiceProviderModel request)
        {
            string errorCode = RegisterServiceProviderModel.IsRegisterSubcontracorModelValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var emailExist = session.Query<Aspnetuserdetails>().Where(x => x.useremail == request.Email).Any();
            if (emailExist)
            {
                return BadRequestApiResponse(CommonConsts.E269);
            }

            var existingUser = UserManager.FindByName(request.login);
            if (existingUser != null)
            {
                return BadRequestApiResponse(CommonConsts.E162);
            }

            var cultures = homeApiRepository.RetrieveOptionSet("contact", "new_jezyk");
            var cultureList = cultures.Options.ToList();
            var newCulture = cultureList.Where(x => x.Label.LocalizedLabels[0].Label.ToUpper() == Culture.ToString().ToUpper().Substring(0, 2))
                .Select(x => x.Value).FirstOrDefault();
            if (newCulture == null)
            {
                return BadRequestApiResponse(CommonConsts.E112);
            }

            var services = registerApiRepository.GetAllTypesServices(Culture);
            foreach (var item in request.ProvidedServices)
            {
                if (!services.Any(x => x.serviceId == item.serviceId))
                {
                    return BadRequestApiResponse(CommonConsts.E113);
                }
            }

            var distanceArea = homeApiRepository.RetrieveOptionSet("account", "new_obszardzialalnosci");
            var distanceAreaList = distanceArea.Options.ToList();
            if (!distanceAreaList.Any(x => x.Value.ToString() == request.companyBusinessArea))
            {
                return BadRequestApiResponse(CommonConsts.E114);
            }

            request.countryCode = newCulture.ToString();
            request.culture = Culture.ToString();

            if (!(request.lat.HasValue && request.lng.HasValue))
            {
                var serviceCoordinates = GetCoordinates(request.city, request.street, request.postalCode);
                if (serviceCoordinates.results.Count() > 0)
                {
                    request.lat = serviceCoordinates.results[0].geometry.location.lat;
                    request.lng = serviceCoordinates.results[0].geometry.location.lng;
                    var countryCode = serviceCoordinates.results[0].address_components.Where(x => x.types.Contains("country"))
                    .Select(x => x.short_name).FirstOrDefault();
                    request.culture = countryCode;
                }
                else
                {
                    return BadRequestApiResponse(CommonConsts.E166);
                }
            }

            var result = registerApiRepository.RegisterServiceProvider(request);

            if (result.status == CommonConsts.ERROR)
            {
                return BadRequestApiResponse(result.code);
            }

            await ServiceAppNewRelic.RecordAsync("provider_registered", ServiceAppNewRelic.ReadCampaignAttributes(Request));

            var response = await GetTokenResponse(new TokenRequest { UserName = request.login, Password = request.password });
            string resultJSON = response.Content.ReadAsStringAsync().Result;
            var responseResult = JsonConvert.DeserializeObject<TokenResponse>(resultJSON);

            return Ok(responseResult);
        }

        /// <summary>
        /// Weryfikacja drogą SMS konto do rejestracji
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult AccountVerification(SMSVerification request)
        {
            string msg = Resources.GetString("VerificationCode", Culture);
            bool resultSendSMS = false;

            var errorCode = SMSVerification.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            TimeSpan retryAfter;
            if (!SmsVerificationRateLimiter.TryReserve(request.Phone, DateTime.UtcNow, out retryAfter))
            {
                var retryMinutes = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalMinutes));
                var response = Request.CreateResponse((HttpStatusCode)429, new ErrorMessage
                {
                    Code = "SMS_RATE_LIMITED",
                    Message = $"Too many verification code requests. Try again in {retryMinutes} minute(s)."
                });
                response.Headers.Add("Retry-After", Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString());
                return ResponseMessage(response);
            }

            using (var client = new WebClient())
            {
                if (!string.IsNullOrEmpty(request.Phone))
                {
                    new_kodweryfikacyjny codeVerification = registerApiRepository.GetActualCodeVerification();
                    resultSendSMS = SmsHelper.SendSMS(request.Phone, $"{msg} {codeVerification.new_Kodweryfikacyjny}", client);
                }
            }

            if (resultSendSMS)
            {
                return StatusCode(HttpStatusCode.NoContent);
            }
            else
            {
                return BadRequestApiResponse(CommonConsts.E004);
            }
        }

        /// <summary>
        /// Weryfikacja poprawności wpisanego kodu telefonu
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult CheckVerificationCode(SmsCodeVerification request)
        {
            string errorCode = SmsCodeVerification.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            var result = registerApiRepository.CheckVerificationCode(request.Code);

            if (!result)
            {
                return BadRequestApiResponse(CommonConsts.E006);
            }

            return StatusCode(HttpStatusCode.NoContent);
        }

        /// <summary>
        /// Rejestracja kontaktow do powiadomienia sms/email
        /// </summary>
        /// <param name="request">request</param>
        /// <returns></returns>
        [HttpPost]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult RequestContacts(RequestContactModel request)
        {
            string errorCode = RequestContactModel.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            registerApiRepository.RequestContacts(request, new Guid(userDetail.useridcrm));
            return StatusCode(HttpStatusCode.NoContent);
        }

        /// <summary>
        /// Weryfikacja czy dany login istnieje
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        public IHttpActionResult GetLoginExists(RegisterModel request)
        {
            if (request == null)
            {
                return BadRequestApiResponse(CommonConsts.E502);
            }

            if (string.IsNullOrEmpty(request.login))
            {
                return BadRequestApiResponse(CommonConsts.E108);
            }

            if (session.Query<Aspnetusers>().Any(x => x.username == request.login))
            {
                return BadRequestApiResponse(CommonConsts.E036);
            }

            if (session.Query<Aspnetuserdetails>().Any(x => x.useremail == request.Email))
            {
                return BadRequestApiResponse(CommonConsts.E269);
            }

            return StatusCode(HttpStatusCode.NoContent);
        }
    }
}