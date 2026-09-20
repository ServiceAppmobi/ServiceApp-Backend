using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Areas.API.Repostories;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Web.Http;
using RoyalApps.Helpers;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.ResponseModel;

namespace RoyalApps.Areas.API
{
    public class RealEstateController : ApiControllerBase
    {
        private readonly IHomeApiRepository _homeApiRepository;
   
        private readonly IRealEstateApiRepository _realEstateApiRepository;


        public RealEstateController(IHomeApiRepository homeApiRepository, IHomeRepository homeRepository, 
            IRealEstateApiRepository realEstateApiRepository) : base(homeRepository)
        {
            _homeApiRepository = homeApiRepository;
            _realEstateApiRepository = realEstateApiRepository;
        }

     


        #region Nieruchomości

        /// <summary>
        /// Mieszkania użytkownika
        /// </summary>
        /// <returns>RealEstateResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetLocals()
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    Aspnetuserdetails userDetail = _homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);

                    // lista lokali
                    List<LocalModel> localsList = new List<LocalModel>();
                    var locals = _realEstateApiRepository.GetLocals(new Guid(userDetail.useridcrm), IsUserAdmin);

                    foreach(var local in locals)
                    {
                        LocalModel localModel = new LocalModel()
                        {
                            name = local.new_name,
                            type = local.new_Typ != null ? local.new_Typ.Value.ToString() : null,
                            building = local.new_Budynek != null ? local.new_Budynek.Name : null,
                            street = local.new_Ulica != null ? local.new_Ulica.Name : null,
                            area = local.new_Powierzchniaieszkaniawm2 != null ? local.new_Powierzchniaieszkaniawm2.Value : 0,
                            participation = local.new_Udzialwbudynku != null ? local.new_Udzialwbudynku.Value : 0,
                            owner = local.new_Wlasciciel != null ? local.new_Wlasciciel.Name : null,
                            status = local.new_Stanprawny != null ? MapHelper.GetLocalName(local.new_Stanprawny.Value) : null
                        };
                        localsList.Add(localModel);
                    };

                    RealEstateResponseMessage<string, LocalModel> model = new RealEstateResponseMessage<string, LocalModel>()
                    {
                        status = "OK",
                        data = localsList
                    };                   

                    // przygotowanie response
                    return JsonHelper<RealEstateResponseMessage<string, LocalModel>>.CreateResponse(model);                    
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E067, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        /// <summary>
        /// Piwnica użytkownika
        /// </summary>
        /// <returns>RealEstateResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetBasements()
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    Aspnetuserdetails userDetail = _homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);

                    // lista lokali
                    List<BasementModel> basementList = new List<BasementModel>();
                    var Basements = _realEstateApiRepository.GetBasements(new Guid(userDetail.useridcrm), IsUserAdmin, new Guid(userDetail.usercommunityid));

                    foreach (var basement in Basements)
                    {
                        BasementModel basementModel = new BasementModel()
                        {
                            name = basement.new_name,
                            building = basement.new_Budynek != null ? basement.new_Budynek.Name : null,
                            street = basement.new_Ulica != null ? basement.new_Ulica.Name : null,
                            area = basement.new_Powierzchniawm2 != null ? basement.new_Powierzchniawm2.Value : 0,
                            participation = basement.new_Udzialwpowierdzchnibudynku != null ? basement.new_Udzialwpowierdzchnibudynku.Value : 0,
                            owner = basement.new_Wlasciciel1 != null ? basement.new_Wlasciciel1.Name : null,
                            status = basement.new_Statusprawny != null ? MapHelper.GetLegalStatusBasement(basement.new_Statusprawny.Value) : null
                        };
                        basementList.Add(basementModel);
                    };

                    RealEstateResponseMessage<string, BasementModel> model = new RealEstateResponseMessage<string, BasementModel>()
                    {
                        status = "OK",
                        data = basementList
                    };

                    // przygotowanie response
                    return JsonHelper<RealEstateResponseMessage<string, BasementModel>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E068, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        /// <summary>
        /// Garaże użytkownika
        /// </summary>
        /// <returns>RealEstateResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetGarages()
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    Aspnetuserdetails userDetail = _homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);

                    // lista lokali
                    List<GarageModel> garageList = new List<GarageModel>();
                    var Garages = _realEstateApiRepository.GetBasements(new Guid(userDetail.useridcrm), IsUserAdmin, new Guid(userDetail.usercommunityid));

                    foreach (var garage in Garages)
                    {
                        GarageModel garageModel = new GarageModel()
                        {
                            name = garage.new_name,
                            street = garage.new_Ulica != null ? garage.new_Ulica.Name : null,
                            postalCode = garage.new_Kodpocztowy != null ? garage.new_Kodpocztowy.Name : null,
                            city = garage.new_Miejscowosc != null ? garage.new_Miejscowosc.Name : null,
                            area = garage.new_Powierzchniawm2 != null ? garage.new_Powierzchniawm2.Value : 0,
                            owner = garage.new_Wlasciciel1 != null ? garage.new_Wlasciciel1.Name : null,
                            status = garage.new_Statusprawny != null ? MapHelper.GetLegalStatusGarage(garage.new_Statusprawny.Value) : null
                        };
                        garageList.Add(garageModel);
                    };

                    RealEstateResponseMessage<string, GarageModel> model = new RealEstateResponseMessage<string, GarageModel>()
                    {
                        status = "OK",
                        data = garageList
                    };

                    // przygotowanie response
                    return JsonHelper<RealEstateResponseMessage<string, GarageModel>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E069, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }

        /// <summary>
        /// Parkingi użytkowników
        /// </summary>
        /// <returns>RealEstateResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetParkings()
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    Aspnetuserdetails userDetail = _homeApiRepository.LoggedUserDetails(authUser.userId);

                    // sprawdzamy czy jest adminem
                    bool IsUserAdmin = CheckIsAdmin(userDetail);

                    // lista lokali
                    List<ParkingModel> parkingList = new List<ParkingModel>();
                    var Parkings = _realEstateApiRepository.GetParkings(new Guid(userDetail.useridcrm), IsUserAdmin, new Guid(userDetail.usercommunityid));

                    foreach (var parking in Parkings)
                    {
                        ParkingModel parkingModel = new ParkingModel()
                        {
                            name = parking.new_name,
                            street = parking.new_Adres1 != null ? parking.new_Adres1.Name : null,
                            postalCode = parking.new_Kodpocztowy != null ? parking.new_Kodpocztowy.Name : null,
                            city = parking.new_Miejcowosc != null ? parking.new_Miejcowosc.Name : null,
                            area = parking.new_Powerzchniawm2 != null ? parking.new_Powerzchniawm2.Value : 0,
                            owner = parking.new_Wlasciciel != null ? parking.new_Wlasciciel.Name : null,
                            status = parking.new_Statusprawny != null ? MapHelper.GetLegalStatusGarage(parking.new_Statusprawny.Value) : null
                        };
                        parkingList.Add(parkingModel);
                    };

                    RealEstateResponseMessage<string, ParkingModel> model = new RealEstateResponseMessage<string, ParkingModel>()
                    {
                        status = "OK",
                        data = parkingList
                    };

                    // przygotowanie response
                    return JsonHelper<RealEstateResponseMessage<string, ParkingModel>>.CreateResponse(model);
                }

                return null;
            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E070, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }
        }


        #endregion

       

    }
}