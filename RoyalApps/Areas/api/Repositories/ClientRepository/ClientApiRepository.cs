using LinqKit;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Tooling.Connector;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Repositories;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xrm;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// ServiceApiRepository
    /// </summary>
    public class ClientApiRepository : BaseRepository, IClientApiRepository
    {
        /// <summary>
        /// Usługi zaakceptowane
        /// </summary>
        /// <param name="id"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public List<ServiceOrderToTranslate> GetAcceptedOrders(Guid id, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
 
                var statusCodeId = new OptionSetValue(1);
                var services = 
                    (from x in svcContext.new_zlecenieuslugiSet
                     where
                    x.new_Uslugazleconaprzez.Id == id
                    && x.new_Firmaprzyjmujacazlecenie != null
                    && x.new_Potwierdzenieprzyjeciazlecenia == true
                    && x.statuscode == statusCodeId
                     select 
                        new
                        {
                            x.Id,
                            x.new_Datarozpoczeciazlecenia,
                            x.new_Datazakonczeniazlecenia,
                            x.new_Firmaprzyjmujacazlecenie,
                            x.new_Ulica,
                            x.new_Numer,
                            x.new_Miejscowosc,
                            x.new_Panstwo,
                            x.new_Kodpocztowy,
                            x.new_Rodzajuslugi
                        }).ToList().OrderByDescending(x => x.new_Datarozpoczeciazlecenia);

                List<ServiceOrderToTranslate> servicesList = new List<ServiceOrderToTranslate>();

                OptionSetValue language = GetLanguageOption(culture);
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

                foreach (var item in services)
                {
                    string translation = null;
                    translation = translations.Where(x => item.new_Rodzajuslugi != null && x.Id == item.new_Rodzajuslugi.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();

                    var service = new ServiceOrderToTranslate()
                    {
                        id = item.Id,
                        serviceName = translation == null? (item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Name : string.Empty) : translation,
                        startDateTime = item.new_Datarozpoczeciazlecenia?.ToString(),
                        endDateTime = item.new_Datazakonczeniazlecenia?.ToString(),
                        city = item.new_Miejscowosc != null ? item.new_Miejscowosc.Name : string.Empty,
                        country = item.new_Panstwo != null ? item.new_Panstwo.Name : string.Empty,
                        street = item.new_Ulica != null ? item.new_Ulica.Name : string.Empty,
                        number = item.new_Numer !=null ? item.new_Numer : string.Empty,
                        serviceProvider = item.new_Firmaprzyjmujacazlecenie != null ? item.new_Firmaprzyjmujacazlecenie.Name : string.Empty,
                        postalCode = item.new_Kodpocztowy != null ? item.new_Kodpocztowy.Name : string.Empty,
                        serviceId = item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Id.ToString() : string.Empty,
                        countryId = item.new_Panstwo?.Id.ToString() ?? string.Empty
                    };

                    servicesList.Add(service);
                }

                return servicesList;
            }
        }

        /// <summary>
        /// Get pending orders
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public List<ServiceOrderToTranslate> GetPendingOrders(Guid userId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
   
                var statusCodeId = new OptionSetValue(1);
                var services = (from order in svcContext.CreateQuery<new_zlecenieuslugi>()
                                where order.new_Uslugazleconaprzez.Id == userId
                                && (order.new_Firmaprzyjmujacazlecenie == null
                                    || (order.new_rozpoczeta_platnosc != null && order.new_rozpoczeta_platnosc == true))
                                && order.new_Potwierdzenieprzyjeciazlecenia == false
                                && order.statuscode == statusCodeId
                                orderby order.new_Datarozpoczeciazlecenia descending
                                select new
                                {
                                    order.Id,
                                    order.new_Rodzajuslugi,
                                    order.new_Datarozpoczeciazlecenia,
                                    order.new_Datazakonczeniazlecenia,
                                    order.new_Miejscowosc,
                                    order.new_Panstwo,
                                    order.new_Numer,
                                    order.new_Ulica,
                                    order.new_Kodpocztowy
                                }).ToList();

                var serviceIds = services.Select(x => x.Id).ToList();

                List<AnnotationDetails> issueAnnotationList = new List<AnnotationDetails>();

                if (serviceIds.Any())
                {
                    var predicate = PredicateBuilder.New<Annotation>();
                    foreach (var itemId in serviceIds)
                    {
                        var tempGuid = itemId;
                        predicate = predicate.Or(p => p.ObjectId.Id == (Guid)tempGuid && p.ObjectTypeCode == CommonConsts.ServiceOrderEntityName 
                        && p.Subject == CommonConsts.IssueDescription);
                    }

                    issueAnnotationList = svcContext.CreateQuery<Annotation>().AsExpandable().Where(predicate)
                            .Select(x => new AnnotationDetails { ObjectId = x.ObjectId.Id, NoteText = x.NoteText }).ToList();
                }

                List < ServiceOrderToTranslate > servicesList = new List<ServiceOrderToTranslate>();

                OptionSetValue language = GetLanguageOption(culture);
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

                foreach (var item in services)
                {
                    string translation = null;
                    translation = translations.Where(x => item.new_Rodzajuslugi != null && x.Id == item.new_Rodzajuslugi.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();

                    var service = new ServiceOrderToTranslate()
                    {
                        id = item.Id,
                        serviceId = item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Id.ToString() : string.Empty,
                        serviceName = translation == null? (item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Name : string.Empty) : translation,
                        startDateTime = item.new_Datarozpoczeciazlecenia?.ToString(),
                        endDateTime = item.new_Datazakonczeniazlecenia?.ToString(),
                        city = item.new_Miejscowosc != null ? item.new_Miejscowosc.Name : string.Empty,
                        country = item.new_Panstwo != null ? item.new_Panstwo.Name : string.Empty,
                        countryId = item.new_Panstwo?.Id.ToString() ?? string.Empty,
                        number = item.new_Numer,
                        street = item.new_Ulica != null ? item.new_Ulica.Name : string.Empty,
                        postalCode = item.new_Kodpocztowy != null ? item.new_Kodpocztowy.Name : string.Empty,
                        issueDescription = issueAnnotationList.Where(x => x.ObjectId == item.Id).Select(x => x.NoteText).FirstOrDefault()
                    };

                    servicesList.Add(service);
                }

                return servicesList;
            }
        }

        /// <summary>
        /// Get compleated orders
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public List<ServiceOrderToTranslate> GetCompletedOrders(Guid userId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                   
                var statusCodeId = new OptionSetValue(100000000);
                var services = (from x in svcContext.new_zlecenieuslugiSet
                                join a in svcContext.new_opiniaklientaSet
                                on x.Id equals a.new_Zlecenieuslugi.Id into opinions
                                from opinion in opinions.DefaultIfEmpty()
                                where
                                    x.new_Uslugazleconaprzez.Id == userId
                                    && x.new_Firmaprzyjmujacazlecenie != null
                                    && x.new_Potwierdzenieprzyjeciazlecenia == true
                                    && x.statuscode == statusCodeId
                                select 
                                    new
                                    {
                                        x.Id,
                                        x.new_Datarozpoczeciazlecenia,
                                        x.new_Datazakonczeniazlecenia,
                                        x.new_Firmaprzyjmujacazlecenie,
                                        x.new_Datazamknieciazlecenia,
                                        x.new_Ulica,
                                        x.new_Numer,
                                        x.new_Miejscowosc,
                                        x.new_Panstwo,
                                        x.new_Kodpocztowy,
                                        x.new_Rodzajuslugi,
                                        countryID = x.new_Panstwo == null ? (Guid?)null : x.new_Panstwo.Id,
                                        rating = opinion.new_Poziomzadowolenia,
                                        opinion = opinion.new_opiniaklientaId
                                    }).ToList().OrderByDescending(x => x.new_Datarozpoczeciazlecenia);


                var opinionsId = services.Where(x => x.opinion != null)
                    .Select(x => x.opinion.Value).ToList();

                List<AnnotationDetails> annotationDetailsList = new List<AnnotationDetails>();

                if (opinionsId.Any())
                {
                    var predicate = PredicateBuilder.New<Annotation>();
                    foreach (var itemId in opinionsId)
                    {
                        var tempGuid = itemId;
                        predicate = predicate.Or(p => p.ObjectId.Id == (Guid)tempGuid && p.ObjectTypeCode == new_opiniaklienta.EntityLogicalName);
                    }

                    annotationDetailsList = svcContext.CreateQuery<Annotation>().AsExpandable().Where(predicate)
                        .Select(x => new AnnotationDetails { ObjectId = x.ObjectId.Id, NoteText = x.NoteText }).ToList();
                }

                List<ServiceOrderToTranslate> servicesList = new List<ServiceOrderToTranslate>();
                ServiceOrderToTranslate service = new ServiceOrderToTranslate();

                OptionSetValue language = GetLanguageOption(culture);
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

                foreach (var item in services)
                {
                    string translation = null;
                    translation = translations.Where(x => item.new_Rodzajuslugi != null && x.Id == item.new_Rodzajuslugi.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();

                    service = new ServiceOrderToTranslate()
                    {
                        id = item.Id,
                        serviceId = item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Id.ToString() : string.Empty,
                        serviceName = translation == null? (item.new_Rodzajuslugi!= null ? item.new_Rodzajuslugi.Name : string.Empty) : translation,
                        startDateTime = item.new_Datarozpoczeciazlecenia?.ToString(),
                        endDateTime = item.new_Datazakonczeniazlecenia?.ToString(),
                        closedDateTime = item.new_Datazamknieciazlecenia?.ToString(),
                        city = item.new_Miejscowosc != null ? item.new_Miejscowosc.Name : string.Empty,
                        country = item.new_Panstwo != null ? item.new_Panstwo.Name : string.Empty,
                        countryId = item.new_Panstwo?.Id.ToString() ?? string.Empty,
                        number = item.new_Numer,
                        street = item.new_Ulica != null ? item.new_Ulica.Name : string.Empty,
                        postalCode = item.new_Kodpocztowy != null ? item.new_Kodpocztowy.Name : string.Empty,
                        serviceProvider = item.new_Firmaprzyjmujacazlecenie != null ? item.new_Firmaprzyjmujacazlecenie.Name : string.Empty,
                        rating = RatingTranslator.FromCrmRating(item.rating),
                        opinion = annotationDetailsList.Where(x => item.opinion != null && x.ObjectId == item.opinion.Value).Select(x => x.NoteText).FirstOrDefault()
                    };

                    servicesList.Add(service);
                }

                return servicesList;
            }
        }

        /// <summary>
        /// Closing performed order
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public OperationResult<CrmUserBase> CloseOrder(Guid userId, Guid serviceId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
    
                var statusCodeClosedId = new OptionSetValue(100000000);
                var statusCodeDeletedId = new OptionSetValue(100000001);

                new_zlecenieuslugi service = svcContext.CreateQuery<new_zlecenieuslugi>()
                    .FirstOrDefault(x => x.Id == serviceId
                    && x.new_Uslugazleconaprzez.Id != null
                    && x.new_Uslugazleconaprzez.Id == userId
                    && x.new_Potwierdzenieprzyjeciazlecenia != null 
                    && x.new_Potwierdzenieprzyjeciazlecenia == true
                    && x.new_Firmaprzyjmujacazlecenie !=null
                    && x.statuscode != null
                    && x.statuscode.Value != statusCodeClosedId.Value
                    && x.statuscode.Value != statusCodeDeletedId.Value);

                var count = 0;

                if (service != null)
                {
                    service.statuscode = statusCodeClosedId;
                    svcContext.UpdateObject(service);

                    svcContext.SaveChanges();

                    service = svcContext.new_zlecenieuslugiSet.Where(x => x.Id == serviceId).FirstOrDefault();
                    service.new_Datazamknieciazlecenia = service.ModifiedOn;
                    svcContext.UpdateObject(service);
                    count = svcContext.SaveChanges().Count;
                }

                if (count == 1)
                {
                    var provicerCrmUserId = svcContext.CreateQuery<Account>()
                        .Where(x => x.Id == service.new_Firmaprzyjmujacazlecenie.Id)
                        .Select(x => x.PrimaryContactId.Id).FirstOrDefault();

                    return new OperationResult<CrmUserBase>(true, null,
                        new CrmUserBase { UserId = provicerCrmUserId });
                }
                else
                {
                    return new OperationResult<CrmUserBase>(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E039,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E039}", culture)
                        });
                }
            }
        }

        /// <summary>
        /// Delete pending order
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public BaseOperationResult DeletePendingOrder(Guid userId, Guid serviceId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var statusCodeDeletedId = new OptionSetValue(100000001);
                var statusCodeClosedId = new OptionSetValue(100000000);

                new_zlecenieuslugi service = svcContext.CreateQuery<new_zlecenieuslugi>()
                    .FirstOrDefault(x => x.Id == serviceId 
                    && x.new_Uslugazleconaprzez.Id != null
                    && x.new_Uslugazleconaprzez.Id == userId
                    && (x.new_Potwierdzenieprzyjeciazlecenia ==null || x.new_Potwierdzenieprzyjeciazlecenia == false)
                    //&& x.new_Firmaprzyjmujcazlecenie ==null //TODO: to clarify
                    && x.statuscode != null
                    && x.statuscode.Value != statusCodeDeletedId.Value
                    && x.statuscode.Value != statusCodeClosedId.Value);

                var count = 0;

                if (service != null)
                {
                    service.statuscode = statusCodeDeletedId;
                    svcContext.UpdateObject(service);
                    count = svcContext.SaveChanges().Count;
                }

                if (count == 1)
                {
                    var inactiveStatuscode = new OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Inactive);

                    var orderInfoToClose = svcContext.CreateQuery<new_z>()
                        .Where(x => x.new_InformacjawysanadofirmId != null
                            && x.new_InformacjawysanadofirmId.Id == serviceId
                            ).ToList();

                    foreach (var item in orderInfoToClose)
                    {
                        item.statuscode = inactiveStatuscode;
                        svcContext.UpdateObject(item);
                    }

                    svcContext.SaveChanges();

                    return new BaseOperationResult(true);
                }
                else
                {
                    return new BaseOperationResult(false, 
                        new ErrorMessage { Code = CommonConsts.E039,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E039}", culture) });
                }
            }
        }

        /// <summary>
        /// Set order realization date and issue description
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <param name="startDate"></param>
        /// <param name="endDate"></param>
        /// <param name="issueDescription"></param>
        /// <returns></returns>
        public BaseOperationResult SetDatesAndIssueDescription(Guid userId, Guid serviceId,
            CultureInfo culture, DateTime startDate, DateTime? endDate, string issueDescription)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var statusCodeAccepted = new OptionSetValue(1);

                new_zlecenieuslugi service = svcContext.CreateQuery<new_zlecenieuslugi>()
                    .FirstOrDefault(x => x.Id == serviceId
                    && x.new_Uslugazleconaprzez.Id != null
                    && x.new_Uslugazleconaprzez.Id == userId
                    && (x.new_Potwierdzenieprzyjeciazlecenia == null || x.new_Potwierdzenieprzyjeciazlecenia == false)
                    && x.statuscode != null
                    && x.statuscode.Value == statusCodeAccepted.Value);

                var count = 0;

                if (service != null)
                {
                    service.new_Datarozpoczeciazlecenia = startDate;
                    service.new_Datazakonczeniazlecenia = endDate;
                    svcContext.UpdateObject(service);
                    count = svcContext.SaveChanges().Count;
                }

                if (count == 1)
                {
                    var issueAnnotation = svcContext.CreateQuery<Annotation>().FirstOrDefault(
                        x => x.ObjectId.Id == serviceId 
                        && x.ObjectTypeCode == CommonConsts.ServiceOrderEntityName
                        && x.Subject == CommonConsts.IssueDescription);

                    if (issueAnnotation == null)
                    {

                        Annotation annotation = new Annotation();
                        annotation.ObjectTypeCode = CommonConsts.ServiceOrderEntityName;
                        annotation.NoteText = issueDescription;
                        annotation.Subject = CommonConsts.IssueDescription;
                        annotation.ObjectId = new EntityReference(CommonConsts.ServiceOrderEntityName, serviceId);
                        svcContext.AddObject(annotation);

                    }
                    else if (issueDescription == null)
                    {
                        svcContext.DeleteObject(issueAnnotation);
                    }
                    else
                    {
                        issueAnnotation.NoteText = issueDescription;
                        svcContext.UpdateObject(issueAnnotation);
                    }

                    svcContext.SaveChanges();

                    return new BaseOperationResult(true);
                }
                else
                {
                    return new BaseOperationResult(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E039,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E039}", culture)
                        });
                }
            }
        }

        /// <summary>
        /// Set opinion to closed order
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <param name="rating"></param>
        /// <param name="opinion"></param>
        /// <returns></returns>
        public OperationResult<CrmUserBase> SetOrderOpinion(Guid userId, Guid serviceId,
            CultureInfo culture, int rating, string opinion)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var serviceOrder = svcContext.CreateQuery<new_zlecenieuslugi>()
                    .SingleOrDefault(x => x.Id == serviceId
                    && x.statuscode == (new OptionSetValue(100000000)));

                if (serviceOrder == null)
                {
                    return new OperationResult<CrmUserBase>(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E039,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E039}", culture)
                        });
                }

                new_opiniaklienta clientOpinions = svcContext.CreateQuery<new_opiniaklienta>()
                    .FirstOrDefault(x => x.new_Zlecenieuslugi.Id == serviceId);

                if (clientOpinions == null)
                {
                    EntityReference contactReference = null;
                    string clientName = null;

                    if (serviceOrder.new_Uslugazleconaprzez != null)
                    {
                        contactReference = new EntityReference {
                            Id = serviceOrder.new_Uslugazleconaprzez.Id, LogicalName = Contact.EntityLogicalName };
                        clientName = serviceOrder.new_Uslugazleconaprzez.Name;
                    }
                        
                    EntityReference serviceReference = 
                        new EntityReference { Id = serviceId, LogicalName = new_zlecenieuslugi.EntityLogicalName };

                    EntityReference companyReference = null;

                    if (serviceOrder.new_Firmaprzyjmujacazlecenie != null)
                    {
                        companyReference = new EntityReference { Id = serviceOrder.new_Firmaprzyjmujacazlecenie.Id,
                            LogicalName = Account.EntityLogicalName };
                    }

                    OptionSetValue optionSetRating = RatingTranslator.ToCrmRating(rating);

                    var clientOpinion = new new_opiniaklienta
                    {
                        new_Zlecenieuslugi = serviceReference,
                        new_Poziomzadowolenia = optionSetRating,
                        new_Firma = companyReference,
                        new_name = clientName,
                        new_Kontakt = contactReference
                    };

                    svcContext.AddObject(clientOpinion);
                    svcContext.SaveChanges();

                    Annotation annotation = new Annotation();
                    annotation.ObjectTypeCode = new_opiniaklienta.EntityLogicalName;
                    annotation.NoteText = opinion;
                    annotation.ObjectId = new EntityReference(new_opiniaklienta.EntityLogicalName, clientOpinion.Id);
                    svcContext.AddObject(annotation);
                    svcContext.SaveChanges();

                    var provicerCrmUserId = svcContext.CreateQuery<Account>()
                        .Where(x => x.Id == serviceOrder.new_Firmaprzyjmujacazlecenie.Id)
                        .Select(x => x.PrimaryContactId.Id).FirstOrDefault();

                    return new OperationResult<CrmUserBase>(true, null,
                        new CrmUserBase { UserId = provicerCrmUserId });
                }
                else
                {
                    return new OperationResult<CrmUserBase>(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E253,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E253}", culture)
                        });
                }
            }            
        }
    }
}