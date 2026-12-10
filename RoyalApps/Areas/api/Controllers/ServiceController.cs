using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Areas.API.Repostories;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Http;
using Xrm;
using RoyalApps.Helpers;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Filters;
using System.Net;
using Swashbuckle.Swagger.Annotations;
using RoyalApps.Areas.api.Adapters;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using RoyalApps.Areas.api.Models.OrderModel;
using AutoMapper;
using RoyalApps.Areas.api.Models.NotificationsModel;
using NLog;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Web.Hosting;
using System.Configuration;
using System.Threading.Tasks;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// ServiceController
    /// </summary>
    [ApiAuthorize]
    [Multilanguage]
    [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
    [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
    public class ServiceController : ApiControllerBase
    {
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IServiceApiRepository serviceApiRepository;
        private readonly IRegisterApiRepository registerApiRepository;
        private readonly IPushNotificationAdapter pushNotificationAdapter;
        private readonly INotificationsRepository notificationsRepository;
        private static Logger logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        /// Parameterized constructor for IoC
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="serviceApiRepository"></param>
        /// <param name="registerApiRepository"></param>
        /// <param name="pushNotificationAdapter"></param>
        /// <param name="notificationsRepository"></param>
        public ServiceController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository, IServiceApiRepository serviceApiRepository,
            IRegisterApiRepository registerApiRepository, IPushNotificationAdapter pushNotificationAdapter,
            INotificationsRepository notificationsRepository) : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.serviceApiRepository = serviceApiRepository;
            this.registerApiRepository = registerApiRepository;
            this.pushNotificationAdapter = pushNotificationAdapter;
            this.notificationsRepository = notificationsRepository;
        }

        /// <summary>
        /// Test access to this controller
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        public IHttpActionResult Test()
        {
            return Ok("Test");
        }

        /// <summary>
        /// Rejestracja usługi
        /// </summary>
        /// <param name="request">request</param>
        /// <returns>RegisterResponseMessage</returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(OrderRequestBase))]
        public async Task<IHttpActionResult> RegisterServiceRequest(RegisterServiceModel request)
        {
            logger.Trace("Service API Language: " + Culture != null ? Culture.DisplayName : "N/A");
            string errorCode = RegisterServiceModel.IsValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }
            //var service = registerApiRepository.GetAllTypesServices(Culture);
            //if (!service.Any(x => x.serviceId == new Guid(request.serviceId)))
            //{
            //    return BadRequestApiResponse(CommonConsts.E201);
            //}
            logger.Trace("Service API Language Country: " + request.countryId);

            if (request.countryId != null)
            {
                Guid countryId = Guid.Empty;
                Guid.TryParse(request.countryId, out countryId);

                if (!registerApiRepository.GetCountries().Any(x => x.id == countryId))
                {
                    return BadRequestApiResponse(CommonConsts.E257);
                }
            }

            if (request.placeType == 100000000.ToString() && (request.city.Length > 0 && request.street.Length > 0 && request.postalCode.Length > 0))
            {
                var serviceCoordinates = GetCoordinates(request.city, request.street, request.postalCode);
                if (serviceCoordinates.results.Count() > 0)
                {
                    request.lat = serviceCoordinates.results[0].geometry.location.lat;
                    request.lng = serviceCoordinates.results[0].geometry.location.lng;
                }
                else
                {
                    return BadRequestApiResponse(CommonConsts.E195);
                }
            }

            if (request.placeType == 100000002.ToString())
            {
                var serviceCoordinates = GetCoordinates(request.lat.ToString().Replace(",", "."), request.lng.ToString().Replace(",", "."));
                if (serviceCoordinates.results.Count() > 0)
                {
                    var cityComponent = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.locality));
                    if (cityComponent != null)
                    {
                        request.city = cityComponent.long_name;
                    }
                    var streetComponent = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.route));
                    if (streetComponent != null)
                    {
                        request.street = streetComponent.long_name;
                    }
                    var postalCodeComponent = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.postalCode));
                    if (postalCodeComponent != null)
                    {
                        request.postalCode = postalCodeComponent.long_name;
                    }
                    request.number = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.number))?.long_name;

                    var country = request.number = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.country))?.short_name;

                    request.countryId = homeApiRepository.GetCountryIdByCode(country)?.ToString();
                }
            }

            if (!string.IsNullOrEmpty(request.promotionValidUntil))
            {
                DateTime promotionValidUntil;
                if (!DateTime.TryParse(request.promotionValidUntil, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out promotionValidUntil)
                    || DateTime.UtcNow > promotionValidUntil)
                {
                    return BadRequestApiResponse(CommonConsts.E561);
                }
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = serviceApiRepository.RegisterService(request, new Guid(userDetail.useridcrm));

            await ServiceAppNewRelic.RecordAsync("request_created", ServiceAppNewRelic.ReadCampaignAttributes(Request));

            SavePhotos(request.photos, result);

            string message = Resources.GetString("PushProviderNewServiceRequestMessageText", Culture);
            var deviceRegistrations = notificationsRepository.GetUserDeviceRegistrationsForServiceOrder(new Guid(result));

            var sendPushResult = pushNotificationAdapter.SendPush(deviceRegistrations, message, PushActionType.ProviderServicePending, result);
            
            return Ok(new { Id = new Guid(result), sendPushResult, deviceRegistrations });
        }

        /// <summary>
        /// Szczegóły zlecenia usługi
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(GetServiceResultModel))]
        public IHttpActionResult GetServiceRequest(GetServiceModel request)
        {
            string errorCode = GetServiceModel.IsValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            var result = serviceApiRepository.GetServiceRequest(request, Culture);
            result.photos = GetPhotos(new Guid(request.ServiceRequestId));

            return Ok(result);
        }

        /// <summary>
        /// Szczegóły dostawcy usług
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [Multilanguage]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(ServiceProviderOutputModel))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetServiceProvider(ServiceProviderInputModel request)
        {
            string errorCode = ServiceProviderInputModel.IsValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            Contact contact = homeApiRepository.GetContact(new Guid(request.UserId));
            if (contact == null)
            {

                return BadRequestApiResponse(CommonConsts.E214);
            }

            ServiceProviderOutputModel data = new ServiceProviderOutputModel();
            data.name = contact.FirstName;
            data.surname = contact.LastName;
            data.street = contact.new_Ulica.Name;
            data.nr = contact.new_Budynek != null ? contact.new_Budynek : string.Empty;
            data.city = contact.new_Miejscowosc != null ? contact.new_Miejscowosc.Name : string.Empty;
            data.postalCode = contact.new_Kodpocztowy != null ? contact.new_Kodpocztowy.Name : string.Empty;
            data.phone = contact.MobilePhone;

            var position = homeApiRepository.RetrieveOptionSet("contact", "new_stanowisko");
            var positionList = position.Options.ToList();
            List<AccountTypeModel> accountTypeList = new List<AccountTypeModel>();
            foreach (var item in positionList.Where(x => x.Value == contact.new_Stanowisko.Value))
            {
                AccountTypeModel accountTypeModel = new AccountTypeModel()
                {
                    id = item.Value,
                    name = item.Label.LocalizedLabels[0].Label
                };
                accountTypeList.Add(accountTypeModel);
            }

            TranslateHelper.TanslateAccountType(accountTypeList, Culture.Name);
            data.accountType = accountTypeList.FirstOrDefault() != null ? accountTypeList.FirstOrDefault().name : string.Empty;
            if (contact.new_Kraj != null)
            {
                CountryModel countryModel = new CountryModel() { id = contact.new_Kraj.Id, name = contact.new_Kraj.Name };
                TranslateHelper.TanslateCountries(new List<CountryModel>() { countryModel }, Culture.Name);
                data.country = countryModel.name;
            }

            Account account = homeApiRepository.GetAccountByCrmUser(new Guid(request.UserId));
            if (account != null)
            {
                data.companyName = account.Name;
                data.companyNip = account.new_NIP;
                data.email = account.EMailAddress1;
                if (account.new_Obszardzialalnosci != null)
                {
                    var distanceArea = homeApiRepository.RetrieveOptionSet("account", "new_obszardzialalnosci");
                    var distanceAreaList = distanceArea.Options.ToList();
                    data.companyBusinessArea = distanceAreaList.FirstOrDefault(x => x.Value == account.new_Obszardzialalnosci.Value).Label.LocalizedLabels[0].Label;
                }

                var providedServices = homeApiRepository.GetProvidedServices(new Guid(request.UserId), Culture);
                data.providedServices = providedServices;

            }

            UserOpinionsModel opinions = serviceApiRepository.GetUserOpinions(new UserModel() { userId = request.UserId });
            data.opinionsCount = opinions.opinions.Count.ToString();

            return Ok(data);
        }

        /// <summary>
        /// Lista opinii o wykonawcy
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<UserOpinionModel>))]
        public IHttpActionResult GetServiceProviderOpinions(UserModel request)
        {
            string errorCode = UserModel.IsValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            return Ok(serviceApiRepository.GetUserOpinions(request).opinions);
        }

        /// <summary>
        /// Lista zarejestrowanych firm świadczących usługi
        /// </summary>
        /// <param name="request">request</param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<GroupServiceModel>))]
        public IHttpActionResult GetServiceProviders(GetCompaniesModel request)
        {

            string errorCode = GetCompaniesModel.IsValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }
            var service = registerApiRepository.GetAllTypesServices(Culture);
            if (!service.Any(x => x.serviceId == new Guid(request.serviceId)))
            {
                return BadRequestApiResponse(CommonConsts.E236);
            }

            if (request.placeType == 100000000.ToString())
            {
                var serviceCoordinates = GetCoordinates(request.city, request.street, request.postalCode);
                if (serviceCoordinates.results.Count() > 0)
                {
                    request.lat = serviceCoordinates.results[0].geometry.location.lat;
                    request.lng = serviceCoordinates.results[0].geometry.location.lng;
                }
                else
                {
                    return BadRequestApiResponse(CommonConsts.E235);
                }
            }


            if (request.placeType == 100000002.ToString())
            {
                var serviceCoordinates = GetCoordinates(request.lat.ToString().Replace(",", "."), request.lng.ToString().Replace(",", "."));
                if (serviceCoordinates.results.Count() > 0)
                {
                    var cityComponent = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.locality));
                    if (cityComponent != null)
                    {
                        request.city = cityComponent.long_name;
                    }
                    var streetComponent = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.route));
                    if (streetComponent != null)
                    {
                        request.street = streetComponent.long_name;
                    }
                    var postalCodeComponent = serviceCoordinates.results[0].address_components.FirstOrDefault(x => x.types.Contains(AddressComponent.postalCode));
                    if (postalCodeComponent != null)
                    {
                        request.postalCode = postalCodeComponent.long_name;
                    }
                }
            }

            if (request.placeType != 100000001.ToString())
            {
                var data = GetServiceData(service.FirstOrDefault(x => x.serviceId == new Guid(request.serviceId)).name, request.lat.Value, request.lng.Value);
                registerApiRepository.InsertContact(data, new Guid(request.serviceId));
            }

            // pobieramy opcje obszar działalności
            var distances = homeApiRepository.RetrieveOptionSet("account", "new_obszardzialalnosci");
            var resultList = distances.Options.ToList();

            // lista odległości
            List<DistanceAreaModel> listDistance = new List<DistanceAreaModel>();
            foreach (var item in resultList)
            {
                DistanceAreaModel distanceModel = new DistanceAreaModel()
                {
                    id = item.Value,
                    value = item.Label.LocalizedLabels[0].Label
                };

                listDistance.Add(distanceModel);
            }

            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = serviceApiRepository.GetServiceProviders(new Guid(userDetail.useridcrm), listDistance, request);

            return Ok(result);
        }

        private List<ContactModel> GetServiceData(string serviceName, double lat, double lng)
        {
            var places = SearchPlacesByLatLng(serviceName, lat, lng);
            return GetContactData(places);
        }

        private List<ContactModel> GetContactData(List<string> places)
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            List<ContactModel> contactData = new List<ContactModel>();
            foreach (var item in places)
            {
                HttpClient client = new HttpClient();
                client.BaseAddress = new Uri("https://maps.googleapis.com");
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                HttpMethod _Method = new HttpMethod("Get");
                HttpResponseMessage response;
                var path = string.Format("/maps/api/place/details/json?key={0}&placeid={1}", ConfigurationManager.AppSettings["GoogleAPIkey"], item);
                response = client.GetAsync(path).Result;
                String content = response.Content.ReadAsStringAsync().Result;
                var responseGoogle = Newtonsoft.Json.JsonConvert.DeserializeObject<GooglePlaceDetailModel>(content);
                if (responseGoogle != null && responseGoogle.Status == "OK")
                {
                    ContactModel contact = new ContactModel();
                    contact.phone = responseGoogle.Result.InternationalPhoneNumber;
                    var postalcode = responseGoogle.Result.AddressComponents.Where(x => x.Types.Any(y => y.ToLower().Equals("postal_code"))).FirstOrDefault()?.LongName;
                    contact.postalCode = postalcode;
                    contact.street = responseGoogle.Result.FormattedAddress;
                    contact.name = responseGoogle.Result.Name;
                    contact.lat = responseGoogle.Result.Geometry.Location.Lat.ToString().Replace(",", ".");
                    contact.lng = responseGoogle.Result.Geometry.Location.Lng.ToString().Replace(",", ".");
                    contact.userCrmId = new Guid(userDetail.useridcrm);
                    contactData.Add(contact);
                }
            }
            return contactData;
        }

        private List<string> SearchPlacesByLatLng(string serviceName, double lat, double lng)
        {
            List<string> places = new List<string>();
            var nextToken = "";
            while (true)
            {
                HttpClient client = new HttpClient();
                client.BaseAddress = new Uri("https://maps.googleapis.com");
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                HttpMethod _Method = new HttpMethod("Get");
                HttpResponseMessage response;
                var path = string.Format("/maps/api/place/nearbysearch/json?key={0}&location={1},{2}&radius={3}&types={4}&pagetoken={5}", ConfigurationManager.AppSettings["GoogleAPIkey"], lat.ToString().Replace(",", "."), lng.ToString().Replace(",", "."), 5000, serviceName.ToLower(), nextToken);
                response = client.GetAsync(path).Result;
                String content = response.Content.ReadAsStringAsync().Result;
                var responseGoogle = Newtonsoft.Json.JsonConvert.DeserializeObject<GoogleNearByResponseModel>(content);
                if (responseGoogle != null && responseGoogle.Status == "OK")
                {
                    if (responseGoogle.Results != null && responseGoogle.Results.Count() > 0)
                    {
                        places.AddRange(responseGoogle.Results.Select(x => x.PlaceId).ToList());
                    }
                    nextToken = responseGoogle.NextPageToken;
                    if (string.IsNullOrEmpty(nextToken))
                    {
                        break;
                    }
                }
                else
                {
                    break;
                }
            }
            return places;
        }

        /// <summary>
        /// Lista grup usług
        /// </summary>
        /// <returns></returns>
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<GroupServiceModel>))]
        public IHttpActionResult GetServicesGroups()
        {
            var result = Mapper.Map<List<ServiceIdModel>>(serviceApiRepository.GetServicesGroups(Culture));
            return Ok(Mapper.Map<List<GroupServiceModel>>(result));
        }

        /// <summary>
        /// Lista typów usług
        /// </summary>
        /// <param name="request">request</param>
        /// <returns></returns>
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<ServiceIdModel>))]
        public IHttpActionResult GetServices(TypeServiceModel request)
        {
            string errorCode = TypeServiceModel.IsValid(request);
            if (!string.IsNullOrEmpty(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            var result = serviceApiRepository.GetServices(new Guid(request.ServiceGroupId), Culture);
            return Ok(result);
        }

        [HttpGet]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<PromotionRecipientModel>))]
        [Route("GetPromotionRecipients")]
        public IHttpActionResult GetPromotionRecipients(double radius = 10, int? maxRecipients = null)
        {
            var userDetails = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E515);

            return Ok(serviceApiRepository.GetPromotionRecipients(new Guid(userDetails.useridcrm), radius, maxRecipients));
        }
    }
}