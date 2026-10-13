using iZarzadca.Libs.Extensions;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Microsoft.Xrm.Tooling.Connector;
using Newtonsoft.Json;
using NHibernate;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Repositories;
using RoyalApps.Helpers;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Device.Location;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using Xrm;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// ServiceApiRepository
    /// </summary>
    public class ServiceApiRepository : BaseRepository, IServiceApiRepository
    {
        private readonly ISession _session;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="session"></param>
        public ServiceApiRepository(ISession session)
        {
            _session = session;
        }

        #region Zelecenia

        /// <summary>
        /// Rejestracja usługi w systemie
        /// </summary>
        /// <param name="serviceModel">Model rejestracja usługi</param>
        /// <param name="userCrmId">Model użytkownika</param>
        /// <returns>string</returns>
        public string RegisterService(RegisterServiceModel serviceModel, Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                using (var tran = _session.BeginTransaction())
                {
                    try
                    {
                        Guid subjectId = new Guid(serviceModel.serviceId);
                        EntityReference subject = new EntityReference { Id = subjectId, LogicalName = Subject.EntityLogicalName };

                        string subjectName = svcContext.CreateQuery<Subject>()
                            .Where(x => x.Id == subjectId).Select(x => x.Title).FirstOrDefault();

                        // sprawdzamy czy istnieje taka miejscowość
                        Guid? cityId = null;
                        if (!string.IsNullOrEmpty(serviceModel.city))
                        {
                            var city = svcContext.new_miejscowoscSet.Where(x => x.new_name == serviceModel.city).FirstOrDefault();
                            if (city != null)
                            {
                                cityId = city.Id;
                            }
                            else
                            {
                                // add new city
                                new_miejscowosc newCity = new new_miejscowosc();
                                newCity.new_name = serviceModel.city;
                                svcContext.AddObject(newCity);
                                svcContext.SaveChanges();
                                cityId = newCity.Id;
                            }
                        }
                        // sprawdzamy czy istnieje taki kod pocztowy
                        Guid? postalCodeId = null;
                        if (!string.IsNullOrEmpty(serviceModel.postalCode))
                        {
                            var postalCode = svcContext.new_kodpocztowySet.Where(x => x.new_name == serviceModel.postalCode).FirstOrDefault();
                            if (postalCode != null)
                            {
                                postalCodeId = postalCode.Id;
                            }
                            else
                            {
                                new_kodpocztowy newPostalCode = new new_kodpocztowy();
                                newPostalCode.new_name = serviceModel.postalCode;
                                svcContext.AddObject(newPostalCode);
                                svcContext.SaveChanges();
                                postalCodeId = newPostalCode.Id;

                            }
                        }



                        // sprawdzamy czy istnieje taka ulica


                        if (serviceModel.placeType == 100000001.ToString())
                        {
                            Contact userMD = svcContext.ContactSet.Where(x => x.Id == userCrmId).FirstOrDefault();
                            serviceModel.street = svcContext.new_adresSet.FirstOrDefault(x => x.Id == userMD.new_Ulica.Id).new_name;
                            cityId = userMD.new_Miejscowosc.Id;
                            postalCodeId = userMD.new_Kodpocztowy.Id;
                            serviceModel.lng = userMD.new_lngGeo.GetDouble();
                            serviceModel.lat = userMD.new_latGeo.GetDouble();
                        }
                        Guid? streetId = null;
                        if (!string.IsNullOrEmpty(serviceModel.street))
                        {
                            var street = svcContext.new_ulicaSet.Where(x => x.new_name == serviceModel.street).FirstOrDefault();
                            if (street != null)
                            {
                                streetId = street.Id;
                            }
                            else
                            {
                                // add street
                                new_ulica newStreet = new new_ulica();
                                newStreet.new_name = serviceModel.street;
                                svcContext.AddObject(newStreet);
                                svcContext.SaveChanges();
                                streetId = newStreet.Id;
                            }
                        }

                        // dodajmy nowe zlecenie
                        new_zlecenieuslugi service = new new_zlecenieuslugi();
                        service.new_Rodzajuslugi = subject;
                        EntityReference country = null;
                        if (serviceModel.countryId != null)
                        {
                            Guid countryId = new Guid(serviceModel.countryId);
                            country = new EntityReference { Id = countryId, LogicalName = new_panstwo.EntityLogicalName };
                            service.new_Panstwo = country;
                        }

                        service.new_name = subjectName;
                        service.new_Uslugazleconaprzez = new EntityReference("contact", userCrmId);
                        service.new_Usugaprzyjetaprzez = new EntityReference("contact", userCrmId);
                        if (streetId.HasValue)
                            service.new_Ulica = new EntityReference("new_ulica", streetId.Value);
                        if (cityId.HasValue)
                            service.new_Miejscowosc = new EntityReference("new_miejscowosc", cityId.Value);
                        if (postalCodeId.HasValue)
                            service.new_Kodpocztowy = new EntityReference("new_kodpocztowy", postalCodeId.Value);
                        service.new_Numer = serviceModel.number;
                        service.statuscode = new OptionSetValue(1);
                        service.new_Potwierdzenieprzyjeciazlecenia = false;
                        service.new_lngGeo = serviceModel.lng.ToString();
                        service.new_latGeo = serviceModel.lat.ToString();
                        service.new_Typlokalicacji = new OptionSetValue(int.Parse(serviceModel.placeType));
                        if (!string.IsNullOrEmpty(serviceModel.startDateTime))
                        {
                            service.new_Datarozpoczeciazlecenia = DateTime.Parse(serviceModel.startDateTime);
                        }
                        if (!string.IsNullOrEmpty(serviceModel.endDateTime))
                        {
                            service.new_Datazakonczeniazlecenia = DateTime.Parse(serviceModel.endDateTime);
                        }
                        //service.new_Terminrealizacji = Convert.ToDateTime(serviceModel.date + " " + serviceModel.time);

                        //// add addres from textarea or GPS
                        //if (serviceModel.adress != null)
                        //    service.new_LokalizacjazGPS = serviceModel.adress;

                        svcContext.AddObject(service);
                        var result = svcContext.SaveChanges();

                        // last service ID
                        Guid serviceId = service.Id;

                        // dodanie notatki
                        Annotation annotation = new Annotation();
                        annotation.ObjectTypeCode = new_zlecenieuslugi.EntityLogicalName;
                        annotation.Subject = CommonConsts.IssueDescription;
                        annotation.NoteText = serviceModel.issueDescription;
                        annotation.ObjectId = new EntityReference(new_zlecenieuslugi.EntityLogicalName, serviceId);
                        svcContext.AddObject(annotation);
                        svcContext.SaveChanges();

                        if (serviceModel.photos != null)
                        {
                            foreach (var photo in serviceModel.photos)
                            {
                                if (!string.IsNullOrEmpty(photo))
                                {
                                    Annotation photoAnnotation = new Annotation();
                                    photoAnnotation.ObjectTypeCode = "new_zlecenieuslugi";
                                    photoAnnotation.ObjectId = new EntityReference("new_zlecenieuslugi", serviceId);
                                    photoAnnotation.DocumentBody = photo;
                                    photoAnnotation.FileName = Guid.NewGuid() + ".jpg";
                                    photoAnnotation.MimeType = "image/jpeg";
                                    svcContext.AddObject(photoAnnotation);
                                    svcContext.SaveChanges();
                                }
                            }
                        }

                        // add selected companies
                        foreach (var item in serviceModel.serviceProviders)
                        {
                            var account = (from accountNew in svcContext.AccountSet
                                           join providedService in svcContext.new_swiadczona_usugaSet
                                              on accountNew.Id equals providedService.new_Klient.Id
                                           where accountNew.PrimaryContactId != null
                                           && accountNew.PrimaryContactId.Id == new Guid(item)
                                           && accountNew.BusinessTypeCode == new OptionSetValue(100000001)
                                           && providedService.new_swiadczona_usluga.Id == new Guid(serviceModel.serviceId)
                                           select accountNew).FirstOrDefault();

                            if (account != null)
                            {
                                new_z informationService = new new_z()
                                {
                                    new_name = "Informacja o zgłoszeniu",
                                    new_Osobazglaszajaca = new EntityReference("contact", userCrmId),
                                    new_InformacjawysanadofirmId = new EntityReference("new_zlecenieuslugi", serviceId),
                                    statuscode = new OptionSetValue(1),
                                    new_Informacjawysanado = new EntityReference("account", account.Id)
                                };
                                svcContext.AddObject(informationService);
                                svcContext.SaveChanges();
                            }
                        }

                        return service.Id.ToString();
                    }
                    catch (Exception)
                    {
                        tran.Rollback();
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Get service request
        /// </summary>
        /// <param name="model"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public GetServiceResultModel GetServiceRequest(GetServiceModel model, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                using (var tran = _session.BeginTransaction())
                {
                    try
                    {

                        // temat
                        Guid serviceId = new Guid(model.ServiceRequestId);
                        GetServiceResultModel result = new GetServiceResultModel();
                        var service = svcContext.new_zlecenieuslugiSet.Where(x => x.Id == serviceId).Select(x => new { city = x.new_Miejscowosc, postalCode = x.new_Kodpocztowy, street = x.new_Ulica, customerId = x.new_Uslugazleconaprzez.Id, serviceType = x.new_Rodzajuslugi, startDate = x.new_Datarozpoczeciazlecenia, endDate = x.new_Datazakonczeniazlecenia, status = x.statuscode, rating = x.new_zadowoleniezuslugi }).FirstOrDefault();
                        if (service == null)
                            throw new Exception("Service not found");

                        string city = string.Empty;
                        string postalCode = string.Empty;
                        string street = string.Empty;
                        if (service.city != null)
                        {
                            city = service.city.Name;
                        }
                        if (service.postalCode != null)
                        {
                            postalCode = service.postalCode.Name;
                        }
                        if (service.street != null)
                        {
                            street = service.street.Name;
                        }
                        if (!string.IsNullOrEmpty(city) && !string.IsNullOrEmpty(postalCode) && !string.IsNullOrEmpty(street))
                        {
                            result.serviceAddress = string.Format("{0} {1}, {2}", postalCode, city, street);
                        }
                        Guid parentId = svcContext.SubjectSet.Where(x => x.Id == service.serviceType.Id).Select(x => x.ParentSubject.Id).FirstOrDefault();
                        var parent = svcContext.SubjectSet.Where(x => x.Id == parentId).Select(x => new { x.Id, x.Title }).FirstOrDefault();
                        List<ServiceIdModel> serviceTypesList = new List<ServiceIdModel>()
                        {
                            new ServiceIdModel()
                            {
                                name = service.serviceType.Name,
                                serviceId = service.serviceType.Id
                            },
                            new ServiceIdModel()
                            {
                                name = parent.Title,
                                serviceId = parent.Id
                            },
                        };

                        OptionSetValue language = GetLanguageOption(culture);
                        var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();
                        foreach (var item in serviceTypesList)
                        {
                            string translation = null;
                            translation = translations.Where(x => x.Id == item.serviceId).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                            item.name = translation == null ? item.name : translation;
                        }

                        result.serviceGroupId = parent.Id.ToString();
                        result.serviceGroupName = serviceTypesList.FirstOrDefault(x => x.serviceId == parent.Id).name;
                        result.serviceName = serviceTypesList.FirstOrDefault(x => x.serviceId == service.serviceType.Id).name;

                        result.statusCode = service.status.Value;

                        var contact = svcContext.ContactSet.Where(x => x.Id == service.customerId).Select(x => new { x.Id, x.FirstName, x.LastName }).FirstOrDefault();
                        result.customerId = contact.Id.ToString();
                        result.customerName = string.Format("{0} {1}", contact.LastName, contact.FirstName);
                        if (service.endDate.HasValue)
                            result.endDateTime = service.endDate.Value.ToString("yyyy-MM-dd HH:mm");
                        if (service.startDate.HasValue)
                            result.startDateTime = service.startDate.Value.ToString("yyyy-MM-dd HH:mm");

                        IList<Annotation> annotations = svcContext.AnnotationSet.Where(x => x.ObjectId.Id == serviceId && x.ObjectTypeCode == "new_zlecenieuslugi").ToList();
                        foreach (var annotation in annotations)
                        {
                            if (!string.IsNullOrEmpty(annotation.NoteText))
                            {
                                result.issueDescription = annotation.NoteText;
                            }
                        }

                        List<Guid> serviceProvidersIds = svcContext.new_zSet.Where(x => x.new_InformacjawysanadofirmId.Id == serviceId).Select(x => x.new_Informacjawysanado.Id).ToList();
                        //var serviceProvidersNames = svcContext.AccountSet.Where(x => serviceProvidersIds.Contains(x.PrimaryContactId.Id)).Select(x => x.Name).ToList();

                        foreach (var id in serviceProvidersIds)
                        {
                            string name = svcContext.AccountSet.Where(x => x.Id == id).Select(x => x.Name).FirstOrDefault();
                            if (!string.IsNullOrEmpty(name))
                            {
                                result.serviceProvidersNames.Add(name);
                            }
                        }

                        if (service.rating != null)
                            result.rating = service.rating.Value;

                        return result;
                    }
                    catch (Exception)
                    {
                        tran.Rollback();
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Lista firm
        /// </summary>
        /// <param name="id">userId zalogowanego użytkownika</param>
        /// <param name="listDistance">lista odległości z MD</param>
        /// <param name="serviceModel">request</param>
        /// <returns>Lista obiektów CompanyProfilModel</returns>
        public List<CompanyProfilModel> GetServiceProviders(Guid id, List<DistanceAreaModel> listDistance, GetCompaniesModel serviceModel)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                List<CompanyProfilModel> companyProfilList = new List<CompanyProfilModel>();
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var companies = (from account in svcContext.AccountSet
                                 join providedService in svcContext.new_swiadczona_usugaSet
                                    on account.Id equals providedService.new_Klient.Id
                                 where
                                 account.BusinessTypeCode == new OptionSetValue(100000001)
                                 && providedService.new_swiadczona_usluga.Id == new Guid(serviceModel.serviceId)
                                 select new
                                 {
                                     account.Id,
                                     account.Name,
                                     account.new_Ulica,
                                     account.new_Kodpocztowy,
                                     account.new_Miejscowo,
                                     account.new_Pastwo,
                                     account.new_Obszardzialalnosci,
                                     account.new_Typswiadczonychuslug,
                                     account.new_Numerbudynku,
                                     contactId = account.PrimaryContactId == null ? new Guid() : account.PrimaryContactId.Id,
                                     description = account.Description
                                 }).ToList();

                // get login user Coordinates
                //List<string> userCoordinates = GetUserLoginCoordinates(userId, true);
                if (serviceModel.placeType == 100000001.ToString())
                {
                    Contact userMD = svcContext.ContactSet.Where(x => x.Id == id).FirstOrDefault();
                    serviceModel.lng = userMD.new_lngGeo.GetDouble();
                    serviceModel.lat = userMD.new_latGeo.GetDouble();
                }
                GeoCoordinate userLocation = new GeoCoordinate(serviceModel.lat.Value, serviceModel.lng.Value);
                foreach (var item in companies)
                {

                    #region Pobranie danych adresowych firmy i wyliczenie współrzędnych adresowych oraz odległoś

                    Contact companyContact = svcContext.ContactSet.FirstOrDefault(x => x.Id == item.contactId);
                    if (companyContact == null || companyContact.new_latGeo == null || companyContact.new_lngGeo == null)
                        continue;
                    double latGeo;
                    double lngGeo;
                    if (!double.TryParse(companyContact.new_lngGeo, out lngGeo) || !double.TryParse(companyContact.new_latGeo, out latGeo))
                        continue;
                    GeoCoordinate companyLocation = new GeoCoordinate(latGeo, lngGeo);

                    #endregion


                    // pobieramy odległość użytkownika
                    var userDistanceArea = listDistance.Where(x => x.id == item.new_Obszardzialalnosci.Value).Select(x => x.value).FirstOrDefault();

                    double userDistanceAreatDouble = double.Parse(userDistanceArea.Replace("km", "").Replace(".", ",").Trim());

                    // dodajemy tylko te firmy, których obszar działalności wpada w zakres
                    if ((companyLocation.GetDistanceTo(userLocation) / 1000) <= userDistanceAreatDouble)
                    {
                        #region Pobranie średniej ze zleceń danej firmy

                        var ratings = svcContext.new_zlecenieuslugiSet.Where(x => x.new_Firmaprzyjmujacazlecenie.Id == item.Id).Select(x => x.new_zadowoleniezuslugi != null ? x.new_zadowoleniezuslugi.Value : 0).ToList();
                        int rating = api.Helpers.CommonHelper.GetAverageService(ratings);

                        #endregion

                        CompanyProfilModel companyProfilModel = new CompanyProfilModel()
                        {
                            id = item.contactId,
                            city = item.new_Miejscowo != null ? item.new_Miejscowo.Name : string.Empty,
                            country = item.new_Pastwo != null ? item.new_Pastwo.Name : string.Empty,
                            street = item.new_Ulica != null ? item.new_Ulica.Name : string.Empty,
                            streetNr = item.new_Numerbudynku != null ? item.new_Numerbudynku.Name : string.Empty,
                            postalCode = item.new_Kodpocztowy != null ? item.new_Kodpocztowy.Name : string.Empty,
                            name = item.Name,
                            businessArea = item.new_Obszardzialalnosci.Value,
                            businessAreaValue = userDistanceArea,
                            ratingsNumber = ratings.Count,
                            rating = rating,
                            lat = latGeo,
                            lng = lngGeo,
                            distance = Math.Round(companyLocation.GetDistanceTo(userLocation), 0),
                            description = item.description
                        };
                        companyProfilList.Add(companyProfilModel);
                    }

                };

                return companyProfilList;
            }
        }

        /// <summary>
        /// Get user opinions
        /// </summary>
        /// <param name="userModel"></param>
        /// <returns></returns>
        public UserOpinionsModel GetUserOpinions(UserModel userModel)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var services = svcContext.new_zlecenieuslugiSet.Where(x => x.new_Uslugazleconaprzez.Id == new Guid(userModel.userId) && x.new_Firmaprzyjmujacazlecenie != null && x.new_Potwierdzenieprzyjeciazlecenia == true && x.new_zadowoleniezuslugi != null).Select(x => new { Id = x.Id, companyName = x.new_Firmaprzyjmujacazlecenie.Name, rating = x.new_zadowoleniezuslugi.Value }).ToList();
                UserOpinionsModel result = new UserOpinionsModel();
                foreach (var service in services)
                {
                    UserOpinionModel itemResult = new UserOpinionModel();
                    itemResult.rating = service.rating;
                    itemResult.name = service.companyName;

                    Annotation annotation = svcContext.AnnotationSet.Where(x => x.ObjectId.Id == service.Id && x.ObjectTypeCode == "new_zlecenieuslugi").FirstOrDefault();
                    if (annotation != null)
                    {
                        itemResult.opinion = annotation.NoteText;
                    }
                    result.opinions.Add(itemResult);
                };

                return result;
            }
        }

        /// <summary>
        /// Get service groups
        /// </summary>
        /// <returns></returns>
        public List<GroupServiceModel> GetServicesGroups(CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);                

                Guid subjectId = new Guid("E43D2DF3-DA6D-E511-80EA-3863BB35AF60"); 
                OptionSetValue language = GetLanguageOption(culture);
                var test = svcContext.new_tematy_tlumaczeniaSet.Select(x => new { x.new_Jezyk.Value });
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();
                var subjectList = (from item in svcContext.SubjectSet
                                   where item.ParentSubject.Id == subjectId
                                   select new
                                   {
                                       item.Id,
                                       item.Title
                                   }).ToList();

                List<GroupServiceModel> groupServicesList = new List<GroupServiceModel>();
                GroupServiceModel groupServiceModel = new GroupServiceModel();

                foreach (var item in subjectList)
                {
                    string translation = null;
                    translation = translations.Where(x => x.Id == item.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                    if (translation != null)
                    {
                        groupServiceModel = new GroupServiceModel()
                        {
                            serviceGroupId = item.Id,
                            name = translation == null ? item.Title : translation
                        };

                        groupServicesList.Add(groupServiceModel);
                    }
                }

                return groupServicesList;
            }
        }

        /// <summary>
        /// Get service type by service group id
        /// </summary>
        /// <param name="groupServiceId">/param>
        /// <param mane="culture"></param>
        /// <returns></returns>
        public List<ServiceIdModel> GetServices(Guid groupServiceId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                OptionSetValue language = GetLanguageOption(culture);
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

                var subjectList = (from item in svcContext.SubjectSet
                                   where item.ParentSubject.Id == groupServiceId
                                   select new
                                   {
                                       item.Id,
                                       item.Title
                                   }).ToList();

                List<ServiceIdModel> groupServicesList = new List<ServiceIdModel>();
                ServiceIdModel groupServiceModel = new ServiceIdModel();

                foreach (var item in subjectList)
                {
                    string translation = null;
                    translation = translations.Where(x => x.Id == item.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                    if (translation != null)
                    {
                        groupServiceModel = new ServiceIdModel()
                        {
                            serviceId = item.Id,
                            name = translation == null ? item.Title : translation
                        };
                        groupServicesList.Add(groupServiceModel);
                    }
                }

                return groupServicesList;
            }
        }

        public List<PromotionRecipientModel> GetPromotionRecipients(Guid providerId, double radiusKilometers, int? maxRecipients = null)
        {
            var radius = Math.Max(0, radiusKilometers);
            using (var proxy = new OrganizationService(Connection))
            using (var svcContext = new XrmServiceContext(proxy))
            {
                var provider = svcContext.ContactSet.FirstOrDefault(x => x.Id == providerId);
                if (provider == null)
                    return new List<PromotionRecipientModel>();

                double providerLat;
                double providerLng;
                if (!double.TryParse(provider.new_latGeo, NumberStyles.Float, CultureInfo.InvariantCulture, out providerLat)
                    || !double.TryParse(provider.new_lngGeo, NumberStyles.Float, CultureInfo.InvariantCulture, out providerLng))
                    return new List<PromotionRecipientModel>();

                var providerLocation = new GeoCoordinate(providerLat, providerLng);
                var contacts = svcContext.ContactSet
                    .Where(x => x.Id != providerId && x.new_latGeo != null && x.new_lngGeo != null)
                    .Select(x => new { x.Id, x.FirstName, x.LastName, x.new_Miejscowosc, x.new_latGeo, x.new_lngGeo })
                    .ToList();

                var result = new List<PromotionRecipientModel>();
                foreach (var contact in contacts)
                {
                    double lat;
                    double lng;
                    if (!double.TryParse(contact.new_latGeo, NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                        || !double.TryParse(contact.new_lngGeo, NumberStyles.Float, CultureInfo.InvariantCulture, out lng))
                        continue;

                    var distanceKilometers = providerLocation.GetDistanceTo(new GeoCoordinate(lat, lng)) / 1000d;
                    if (distanceKilometers > radius)
                        continue;

                    result.Add(new PromotionRecipientModel
                    {
                        id = contact.Id,
                        displayName = string.Join(" ", new[] { contact.FirstName, contact.LastName }.Where(x => !string.IsNullOrWhiteSpace(x))),
                        city = contact.new_Miejscowosc != null ? contact.new_Miejscowosc.Name : string.Empty,
                        distanceKilometers = Math.Round(distanceKilometers, 1)
                    });
                }

                var orderedResult = result.OrderBy(x => x.distanceKilometers).AsEnumerable();
                if (maxRecipients.HasValue && maxRecipients.Value > 0)
                    orderedResult = orderedResult.Take(maxRecipients.Value);

                return orderedResult.ToList();
            }
        }

        public PromotionProviderInfo GetPromotionProviderInfo(Guid providerId, Guid serviceId, CultureInfo culture)
        {
            using (var proxy = new OrganizationService(Connection))
            using (var svcContext = new XrmServiceContext(proxy))
            {
                var provider = svcContext.ContactSet
                    .Where(x => x.Id == providerId)
                    .Select(x => new { x.Id, x.FirstName, x.LastName })
                    .FirstOrDefault();
                if (provider == null)
                    return null;

                var providerAccountId = svcContext.AccountSet
                    .Where(x => x.PrimaryContactId.Id == providerId)
                    .Select(x => (Guid?)x.Id)
                    .FirstOrDefault();

                var subject = svcContext.SubjectSet
                    .Where(x => x.Id == serviceId)
                    .Select(x => new { x.Id, x.Title })
                    .FirstOrDefault();
                if (subject == null)
                    return null;

                OptionSetValue language = GetLanguageOption(culture);
                string serviceName = svcContext.new_tematy_tlumaczeniaSet
                    .Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null)
                    .Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie })
                    .ToList()
                    .Where(x => x.Id == serviceId)
                    .Select(x => x.new_Tlumaczenie)
                    .FirstOrDefault() ?? subject.Title;

                return new PromotionProviderInfo
                {
                    providerContactId = provider.Id,
                    providerAccountId = providerAccountId,
                    providerDisplayName = string.Join(" ", new[] { provider.FirstName, provider.LastName }.Where(x => !string.IsNullOrWhiteSpace(x))),
                    serviceId = subject.Id,
                    serviceName = serviceName
                };
            }
        }
        #endregion

        /// <summary>
        /// Pobranie współrzędnych zalogowanego użytkownika
        /// </summary>
        /// <param name="id">userId zalogowanej osoby</param>
        /// <param name="forUserLogin">dla jakiego użytkownika szukamy współrzędnych</param>
        /// <returns></returns>
        private List<string> GetUserLoginCoordinates(Guid id, bool forUserLogin)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                var client = new HttpClient();

                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                // default values
                string userAddresss = string.Empty;

                if (forUserLogin)
                {
                    // pobieramy userId jednostki biznesowej
                    var contact = svcContext.ContactSet.Where(x => x.Id == id).FirstOrDefault();

                    // w pierwszym kroku pobieramy userId firmy przypisanej do kontaktu, która będzie waypoint dla dalszego wyznaczenia zleceń
                    string cityUser = contact.new_Miejscowosc != null ? contact.new_Miejscowosc.Name + "," : string.Empty;
                    string streetUser = contact.new_Ulica != null ? contact.new_Ulica.Name + "," : string.Empty;
                    string postalCodeUser = contact.new_Kodpocztowy != null ? contact.new_Kodpocztowy.Name : string.Empty;
                    userAddresss = cityUser + streetUser + postalCodeUser;
                }
                else
                {
                    // pobieramy userId jednostki biznesowej
                    var contact = svcContext.ContactSet.Where(x => x.Id == id).FirstOrDefault();

                    if (contact != null && contact.new_KlientkontaktId != null)
                    {
                        // w pierwszym kroku pobieramy userId firmy przypisanej do kontaktu, która będzie waypoint dla dalszego wyznaczenia zleceń
                        var account = svcContext.AccountSet.Where(x => x.Id == contact.new_KlientkontaktId.Id).Select(x => new { x.new_Miejscowo, x.new_Kodpocztowy, x.new_Ulica, x.new_Obszardzialalnosci }).FirstOrDefault();
                        string cityUser = account.new_Miejscowo != null ? account.new_Miejscowo.Name + "," : string.Empty;
                        string streetUser = account.new_Ulica != null ? account.new_Ulica.Name + "," : string.Empty;
                        string postalCodeUser = account.new_Kodpocztowy != null ? account.new_Kodpocztowy.Name : string.Empty;
                        userAddresss = cityUser + streetUser + postalCodeUser;
                    }
                    else
                    {
                        throw new Exception(resourceManager.GetString("ContactNoClientError"));
                    }
                }

                // coordinates for user
                var urlCoordinates = "https://maps.googleapis.com/maps/api/geocode/json?key=" + ConfigurationManager.AppSettings["GoogleAPIkey"] + "&address=" + userAddresss;

                // requeset and deserialize to Google Coordinate Model for user 
                var request = new HttpRequestMessage(HttpMethod.Post, urlCoordinates);
                var result = client.SendAsync(request);
                var response = result.Result.Content.ReadAsStringAsync().Result;
                GoogleCoordinateModel userCoordinates = JsonConvert.DeserializeObject<GoogleCoordinateModel>(response);

                string userLat = userCoordinates.results[0].geometry.viewport.northeast.lat.ToString().Replace(",", ".");
                string userLng = userCoordinates.results[0].geometry.viewport.northeast.lng.ToString().Replace(",", ".");

                // return
                List<string> resultList = new List<string>();
                resultList.Add(userLat);
                resultList.Add(userLng);

                return resultList;
            }
        }
    }
}