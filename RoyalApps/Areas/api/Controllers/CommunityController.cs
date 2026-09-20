using Newtonsoft.Json;
using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Areas.API.Repostories;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Web.Http;
using RoyalApps.Helpers;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.api.Filters;
using Swashbuckle.Swagger.Annotations;
using System.Net;
using System.Linq;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;
using NHibernate;
using RoyalApps.Areas.api.Models.CommunityModel;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using static RoyalApps.Areas.API.Models.RegisterReport;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// Community controler
    /// </summary>
    ///
    [ApiAuthorize]
    [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(API.Models.ErrorMessage))]
    [RoutePrefix("api/Community")]
    public class CommunityController : ApiControllerBase
    {
        private readonly IHomeApiRepository homeApiRepository;
        private readonly ICommunityApiRepository communityApiRepository;
        private readonly IAccountRepository accountRepository;
        private readonly ISession session;
        /// <summary>
        /// Parameterized constructor for IoC
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="communityApiRepository"></param>
        public CommunityController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository, ICommunityApiRepository communityApiRepository, IAccountRepository _accountRepository, ISession _session) 
            : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.communityApiRepository = communityApiRepository;
            accountRepository = _accountRepository;
            session = _session;
        }

        /// <summary>
        /// Check if user is community member
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [ApiAuthorize]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(bool))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult CheckIfCommunityMember()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = communityApiRepository.CheckIfCommunityMember(new Guid(userDetail.useridcrm));

            return Ok(result);
        }

        /// <summary>
        /// Get community data
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [ApiAuthorize]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(CommunityModel))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetContactDetails()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var community = communityApiRepository.GetContactDetails(new Guid(userDetail.useridcrm));

            if (community == null)
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            return Ok(community);
        }
        /// <summary>
        /// Get community board members
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<BoardMember>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetCommunityBoardMembers()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var result = communityApiRepository.GetCommunityBoardMembers(new Guid(userDetail.useridcrm));

            if (!result.Any())
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            foreach (var item in result)
            {
                item.Position = Resources.GetString("MemberBoard", Culture);
            }

            return Ok(result);
        }

        /// <summary>
        /// Get community announcemen
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<CommunityAnnouncement>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetAnnouncements()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var crmUserId = new Guid(userDetail.useridcrm);

            //TODO - ustalić czy blokujemy wyswietlanie jak pakiet dla spódzielni wygaśnie

            if (!communityApiRepository.CheckIfCommunityMember(crmUserId))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var result = communityApiRepository.GetAnnouncements(crmUserId);

            return Ok(result);
        }

        /// <summary>
        /// Get user failure reports 
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [Multilanguage]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<FailureReports>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetFailureReports()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var crmUserId = new Guid(userDetail.useridcrm);

            //TODO - ustalić czy blokujemy wyswietlanie jak pakiet dla spódzielni wygaśnie

            if (!communityApiRepository.CheckIfCommunityMember(crmUserId))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var result = communityApiRepository.GetFailureReports(crmUserId);

            foreach (var item in result)
            {
                item.PhotoUrl = GetPhotos(item.Id)?.FirstOrDefault();
            }

            return Ok(result);
        }

        /// <summary>
        /// Register failure report
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [Multilanguage]
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.NoContent)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult RegisterFailureReport(RegisterReport request)
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            var crmUserId = new Guid(userDetail.useridcrm);

            string errorCode = RegisterReport.IsValid(request);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return BadRequestApiResponse(errorCode);
            }

            if (!communityApiRepository.CheckIfCommunityMember(crmUserId))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var failureSubject = homeApiRepository.GetFailureSubjects(Culture);

            if (!failureSubject.Any(x => x.Id == request.SubjectId))
            {
                return BadRequestApiResponse(CommonConsts.E302);
            }

            var incidentId = communityApiRepository.RegisterFailureReport(crmUserId, request, Culture);

            SavePhotos(request.Photo == null? null : new List<string>() { request.Photo }, incidentId.Content);

            return StatusCode(HttpStatusCode.NoContent);
        }           

        #region Wspólnota

        /// <summary>
        /// Lista wspólnot mieszkaniowych
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>CommunityResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetCommunity(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    // szczegóły zalogowanego użytkownika
                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);
                    
                    // wspólnota
                    var community = communityApiRepository.GetCommunity(new Guid(userDetail.usercommunityid), listParamter.selectedCommunityId, IsUserAdmin);

                    // pobieramy dane księgowego
                    var accountant = communityApiRepository.GetAccountant(new Guid(userDetail.usercommunityid), listParamter.selectedCommunityId, IsUserAdmin);

                    CommunityResponseMessage<string, CommunityModel> model = new CommunityResponseMessage<string, CommunityModel>()
                    {
                        status = "OK",
                        data = new CommunityModel()
                        {
                            name = community.Name,
                            address = community.Address1_Line1,
                            nr = community.new_Numerbudynku != null ? community.new_Numerbudynku.Name : null,
                            city = community.Address1_City,
                            postalCode = community.new_Kodpocztowy != null ? community.new_Kodpocztowy.Name : null,
                            region = community.Address1_StateOrProvince,
                            country = community.Address1_Country,
                            phone = community.new_Telefonkomrkowy,
                            email = community.EMailAddress1,
                            contact = community.OwnerId != null ? community.OwnerId.Name : null,
                            skype = community.new_NumerSkype,
                            accountant = accountant.new_Imie + ' ' + accountant.new_name,
                            phoneNr = accountant.new_telefonkomorkowy
                        }
                    };                   

                    // przygotowanie response
                    return JsonHelper<CommunityResponseMessage<string, CommunityModel>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E054, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        /// <summary>
        /// Szczegółowa informacja o wspólnocie
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>CommunityResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetCommunityInfo(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    // szczegóły zalogowanego użytkownika
                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);

                    // wspólnota
                    var community = communityApiRepository.GetCommunity(new Guid(userDetail.usercommunityid), listParamter.selectedCommunityId, IsUserAdmin);

                    CommunityResponseMessage<string, CommunityInfoModel> model = new CommunityResponseMessage<string, CommunityInfoModel>()
                    {
                        status = "OK",
                        data = new CommunityInfoModel()
                        {
                            numberBuildings = community.new_Iloscbudynkow != null ? community.new_Iloscbudynkow.Value : 0,
                            numberDwellings = community.new_Ilosclokali != null ? community.new_Ilosclokali.Value : 0,
                            numberDwellingsCommercial = community.new_Iloscilokalikomercyjnych != null ? community.new_Iloscilokalikomercyjnych.Value : 0,
                            numberCellars = community.new_Iloscpiwnic != null ? community.new_Iloscpiwnic.Value : 0,
                            numberBuildingGarages = community.new_Iloscgarazywbudynku != null ? community.new_Iloscgarazywbudynku.Value : 0,
                            numberExternalGarages = community.new_Iloscgarazyzewnetrznych != null ? community.new_Iloscgarazyzewnetrznych.Value : 0,
                            parkingSpaceBuilding = community.new_Iloscmiejscparkingowych != null ? community.new_Iloscmiejscparkingowych.Value : 0,
                            exterlnalSpaveGarages = community.new_Iloscmiejscparkingowychzewnetrznych != null ? community.new_Iloscmiejscparkingowychzewnetrznych.Value : 0,
                            sumTenants = community.new_Iloscnajemcow != null ? community.new_Iloscnajemcow.Value : 0,
                            sumRenter = community.new_Ilosclokatorow != null ? community.new_Ilosclokatorow.Value : 0,
                            managedSurface = community.new_Sumazarzadcanychpowierzchni != null ? community.new_Sumazarzadcanychpowierzchni.Value : 0
                        }
                    };

                    // przygotowanie response
                    return JsonHelper<CommunityResponseMessage<string, CommunityInfoModel>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E055, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        /// <summary>
        /// Informacje finansowe 
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>CommunityResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetCommunityFinanceInfo(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    // szczegóły zalogowanego użytkownika
                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);

                    // wspólnota
                    listParamter = listParamter != null ? listParamter : new ListParameterModel();
                    var community = communityApiRepository.GetCommunity(new Guid(userDetail.usercommunityid), listParamter.selectedCommunityId, IsUserAdmin);

                    CommunityResponseMessage<string, CommunityFinancialModel> model = new CommunityResponseMessage<string, CommunityFinancialModel>()
                    {
                        status = "OK",
                        data = new CommunityFinancialModel()
                        {
                            pricem2 = community.new_Cenam2lokalu != null ? community.new_Cenam2lokalu : 0,
                            pricem2Commercial = community.new_Cenam2lokalukomercyjnego != null ? community.new_Cenam2lokalukomercyjnego : 0,
                            centralHeating = community.new_Centralneogrzewanie != null ? community.new_Centralneogrzewanie : 0,
                            maintenanceCleanliness = community.new_Utrzymanieczystoci != null ? community.new_Utrzymanieczystoci : 0,
                            modernizationWorks = community.new_Pracemodernizacyjne != null ? community.new_Pracemodernizacyjne : 0,
                            administration = community.new_Administrowanie != null ? community.new_Administrowanie : 0,
                            protection = community.new_Ochrona != null ? community.new_Ochrona : 0,
                            buildingInsurance = community.new_Ubezpieczeniebudynku != null ? community.new_Ubezpieczeniebudynku : 0,
                            repairsAndMaintenance = community.new_Naprawyikonserwacja != null ? community.new_Naprawyikonserwacja : 0,
                            taxesAndPublicFees = community.new_Podatkiiopatypubliczne != null ? community.new_Podatkiiopatypubliczne : 0,
                            repairFundParking = community.new_Funduszremontowyparking != null ? community.new_Funduszremontowyparking : 0,
                            repairFundGarage = community.new_FunduszRemontowyGara != null ? community.new_FunduszRemontowyGara : 0,
                            pricem3WastewaterDischarged = community.new_Cenam3odprowadzonychsciekow != null ? community.new_Cenam3odprowadzonychsciekow : 0,
                            average3HotWater = community.new_sredniezuyciem3cieplejwodynamieszkaca != null ? community.new_sredniezuyciem3cieplejwodynamieszkaca : 0,
                            waterHeating = community.new_Podgrzaniewody != null ? community.new_Podgrzaniewody : 0,
                            electricity = community.new_Energiaelektryczna != null ? community.new_Energiaelektryczna : 0,
                            priceGarbageDisposal = community.new_Wywoznieczystosci != null ? community.new_Wywoznieczystosci : 0,
                            priceGarbageCommercialDisposal = community.new_Cenawywozunieczystosciwlokalukomercyjnym != null ? community.new_Cenawywozunieczystosciwlokalukomercyjnym : 0,
                            priceRentGarage = community.new_Cenawynajeciagarazuwbudynku != null ? community.new_Cenawynajeciagarazuwbudynku : 0,
                            priceRentGarageOutside = community.new_Cenawynajeciagarazuwolnostojacego != null ? community.new_Cenawynajeciagarazuwolnostojacego : 0,
                            priceParkingSpace = community.new_Cenawynajeciamiejscaparkingowegowbudynku != null ? community.new_Cenawynajeciamiejscaparkingowegowbudynku : 0,
                            priceParkingSpaceOutside = community.new_Cenawynajeciamiejscaparkingowegozewnetrzn != null ? community.new_Cenawynajeciamiejscaparkingowegozewnetrzn : 0,
                            pricem2Basement = community.new_Cenam2piwnicy != null ? community.new_Cenam2piwnicy : 0,
                            priceRentingBasement = community.new_Cenawynajmupiwnicy != null ? community.new_Cenawynajmupiwnicy : 0,
                            repairFund = community.new_Funduszremontowy != null ? community.new_Funduszremontowy : 0,
                            pricem3WasteWater = community.new_Cenam3zuzytejwody != null ? community.new_Cenam3zuzytejwody : 0,
                            average3WaterPerCapita = community.new_Sredniezuzyciem3wodynamieszkanca != null ? community.new_Sredniezuzyciem3wodynamieszkanca : 0,
                            monthlySalaryBoard = community.new_Wynagrodzeniemiesiecznedlazarzadu != null ? community.new_Wynagrodzeniemiesiecznedlazarzadu : 0
                        }
                    };

                    // przygotowanie response
                    return JsonHelper<CommunityResponseMessage<string, CommunityFinancialModel>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E056, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        /// <summary>
        /// Członkowie wspólnoty 
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>CommunityResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetCommunityMembers(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // szczegóły zalogowanego użytkownika
                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);
                    List<CommunityMemberModel> comunityMemberList = new List<CommunityMemberModel>();

                    // wspólnota
                    var communities = communityApiRepository.GetCommunityMembers(new Guid(userDetail.usercommunityid));

                    foreach(var item in communities)
                    {
                        CommunityMemberModel comunityModel = new CommunityMemberModel()
                        {
                            name = item.FirstName != null ? item.FirstName : string.Empty,
                            lastName = item.LastName != null ? item.LastName : string.Empty,
                            street = item.new_Ulica != null ? item.new_Ulica.Name : string.Empty,
                            building = item.new_Budynek1 != null ? item.new_Budynek1.Name : string.Empty,
                            local = item.new_Lokal != null ? item.new_Lokal.Name : string.Empty,
                            postalCode = item.new_Kodpocztowy != null ? item.new_Kodpocztowy.Name : string.Empty,
                            city = item.new_Miejscowosc != null ? item.new_Miejscowosc.Name : string.Empty
                        };
                        comunityMemberList.Add(comunityModel);
                    }

                    CommunityResponseMessage<string, List<CommunityMemberModel>> model = new CommunityResponseMessage<string, List<CommunityMemberModel>>()
                    {
                        status = "OK",
                        messages = string.Empty,
                        data = comunityMemberList
                    };

                    // przygotowanie response
                    return JsonHelper<CommunityResponseMessage<string, List<CommunityMemberModel>>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E057, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        /// <summary>
        /// Zarząd
        /// </summary>
        /// <param name="req"></param>
        /// <returns>List CommunityResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetCommunityManagement(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    // szczegóły zalogowanego użytkownika
                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);

                    // wspólnota    
                    listParamter = listParamter != null ? listParamter : new ListParameterModel();
                    var community = communityApiRepository.GetCommunity(new Guid(userDetail.usercommunityid), listParamter.selectedCommunityId, IsUserAdmin);

                    // zarząd
                    var communityManagments = communityApiRepository.GetCommunityManagement(new Guid(userDetail.usercommunityid), listParamter.selectedCommunityId, IsUserAdmin);

                    // lista zarzadu i budowanie response
                    List<CommunityManagmentModel> managmentList = new List<CommunityManagmentModel>();

                    foreach(var managment in communityManagments)
                    {
                        CommunityManagmentModel comunityManagment = new CommunityManagmentModel()
                        {
                            title = Resources.GetString("MemberBoard"),
                            name = community.new_Udostpninazwiska.Value == true ? managment.FirstName : string.Empty,
                            lastName = community.new_Udostpninazwiska.Value == true ? managment.LastName : string.Empty,
                            email = community.new_UdostpniEmail.Value == true ? managment.EMailAddress1 : string.Empty,
                            phone = community.new_Udostpnitelefon.Value == true ? managment.MobilePhone : string.Empty
                        };
                        managmentList.Add(comunityManagment);
                    }

                    CommunityResponseMessage<string, List<CommunityManagmentModel>> model = new CommunityResponseMessage<string, List<CommunityManagmentModel>>()
                    {
                        status = "OK",
                        messages = string.Empty,
                        data = managmentList
                    };

                    // przygotowanie response
                    return JsonHelper<CommunityResponseMessage<string, List<CommunityManagmentModel>>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E058, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        #endregion
        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK)]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        [Route("advances/add")]
        public IHttpActionResult AddAdvance(AddAdvanceRequest request)
        {
            string errorCode = request.IsValid();
            if (!String.IsNullOrEmpty(errorCode))
                return BadRequestApiResponse(errorCode);

            ResponseModel response = communityApiRepository.AddAdvance(request);

            if (response.status == CommonConsts.ERROR)
                return BadRequestApiResponse(response.code);
            else
                return Ok();
        }
    }
} 