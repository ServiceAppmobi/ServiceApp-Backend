using/**/ErrorMessage=RoyalApps.Areas.api.Models.PaymentModel.ErrorMessage;
using iZarzadca.Libs.Extensions;
using LinqKit;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Microsoft.Xrm.Tooling.Connector;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.OrderModel;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Device.Location;
using System.Globalization;
using System.Linq;
using Xrm;

namespace RoyalApps.Areas.api.Repositories.ProviderRepository
{
    /// <summary>
    /// ProviderRepository
    /// </summary>
    public class ProviderRepository : BaseRepository, IProviderRepository
    {
        /// <summary>
        /// Get provider completed orders
        /// </summary>
        /// <param name="userId">provider user id</param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public List<ServiceOrderToTranslate> GetCompletedOrders(Guid userId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    
                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();

                var statusCodeId = new OptionSetValue(100000000);

                var services = (from order in svcContext.new_zlecenieuslugiSet
                                join opinions in svcContext.new_opiniaklientaSet
                                on order.Id equals opinions.new_Zlecenieuslugi.Id into opinionSet
                                from opinion in opinionSet.DefaultIfEmpty()
                                where
                                order.new_Firmaprzyjmujacazlecenie.Id == accountId
                                && order.new_Potwierdzenieprzyjeciazlecenia != null
                                && order.new_Potwierdzenieprzyjeciazlecenia == true
                                && order.statuscode == statusCodeId
                                && order.new_Panstwo != null
                                select
                                new
                                {
                                    order.Id,
                                    order.new_Rodzajuslugi,
                                    order.new_latGeo,
                                    order.new_lngGeo,
                                    order.new_Datarozpoczeciazlecenia,
                                    order.new_Datazakonczeniazlecenia,
                                    opinionId = opinion.new_opiniaklientaId,
                                    rating = opinion.new_Poziomzadowolenia
                                }
                                ).ToList().OrderByDescending(x => x.new_Datarozpoczeciazlecenia);

                var opinionsId = services.Where(x => x.opinionId != null)
                    .Select(x => x.opinionId.Value).ToList();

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
                        serviceName = translation ==null? ( item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Name : string.Empty) : translation,
                        opinion = annotationDetailsList.Where(x => item.opinionId !=null && x.ObjectId == item.opinionId.Value).Select(x => x.NoteText).FirstOrDefault(),
                        rating = RatingTranslator.FromCrmRating(item.rating),
                        lat = item.new_latGeo.GetDouble(),
                        lng = item.new_lngGeo.GetDouble(),
                        startDateTime = item.new_Datarozpoczeciazlecenia == null ? null : item.new_Datarozpoczeciazlecenia.Value.ToString(),
                        endDateTime = item.new_Datazakonczeniazlecenia == null ? null : item.new_Datazakonczeniazlecenia.Value.ToString(),
                    };

                    servicesList.Add(service);
                }

                return servicesList;
            }
        }

        /// <summary>
        /// Get provider completed order details
        /// </summary>
        /// <param name="userId">provider user</param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public List<ServiceOrderToTranslate> GetCompletedOrderDetails(Guid userId, Guid serviceId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();

                var serviceOrderInfo = (from order in svcContext.CreateQuery<new_zlecenieuslugi>()
                                        where
                                        order.new_Firmaprzyjmujacazlecenie.Id == accountId
                                        && order.Id == serviceId
                                        && order.statuscode != null
                                        && order.statuscode.Value == new OptionSetValue(100000000).Value
                                        && order.new_Potwierdzenieprzyjeciazlecenia != null
                                        && order.new_Potwierdzenieprzyjeciazlecenia == true
                                        select
                                        new
                                        {
                                            id = order.Id,
                                            order.new_name,
                                            order.new_Datazamknieciazlecenia,
                                            order.new_Kodpocztowy,
                                            order.new_Numer,
                                            order.new_Panstwo,
                                            order.new_Miejscowosc,
                                            order.new_Ulica,
                                            order.new_latGeo,
                                            order.new_lngGeo,
                                            order.new_Uslugazleconaprzez,
                                            order.new_Rodzajuslugi
                                        }
                                        ).ToList().OrderByDescending(x => x.new_Datazamknieciazlecenia);

                var orders = new List<ServiceOrderToTranslate>();

                var companyContact = svcContext.ContactSet.Where(x => x.Id == userId).Select(x => new { x.new_latGeo, x.new_lngGeo }).FirstOrDefault();

                foreach (var item in serviceOrderInfo)
                {
                    var distance = string.Empty;

                    if (companyContact !=null)
                    {
                        GetDistance(item.new_latGeo, item.new_lngGeo, companyContact.new_latGeo, companyContact.new_lngGeo);
                    }

                    string phone = null;
                    string name = null;
                    string lastname = null;
                    if (item.new_Uslugazleconaprzez != null)
                    {
                        var clientDetails = svcContext.CreateQuery<Contact>()
                            .Where(x => x.Id == item.new_Uslugazleconaprzez.Id)
                            .Select(x =>
                            new
                            {
                                MobilePhone = x.MobilePhone,
                                Name = x.FirstName,
                                LastName = x.LastName
                            }).FirstOrDefault();

                        phone = clientDetails?.MobilePhone;
                        name = clientDetails?.Name;
                        lastname = clientDetails?.LastName;
                    }

                    new_opiniaklienta clientOpinions = svcContext.CreateQuery<new_opiniaklienta>()
                      .FirstOrDefault(x => x.new_Zlecenieuslugi.Id == item.id);

                    Annotation opinion = null;
                    if (clientOpinions != null)
                    {
                        opinion = svcContext.CreateQuery<Annotation>().FirstOrDefault(
                            x => x.ObjectId.Id == clientOpinions.Id
                            && x.ObjectTypeCode == new_opiniaklienta.EntityLogicalName);
                    }

                    var issueAnnotation = svcContext.CreateQuery<Annotation>().FirstOrDefault(
                        x => x.ObjectId.Id == serviceId
                        && x.ObjectTypeCode == CommonConsts.ServiceOrderEntityName
                        && x.Subject == CommonConsts.IssueDescription);


                    OptionSetValue language = GetLanguageOption(culture);
                    string translation = null;

                    if (item.new_Rodzajuslugi != null)
                    {
                        translation = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value
                            && t.new_Temat != null && t.new_Temat.Id == item.new_Rodzajuslugi.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                    }

                    orders.Add(
                        new ServiceOrderToTranslate
                        {
                            id = item.id,
                            serviceId = item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Id.ToString() : string.Empty ,
                            serviceName = translation == null ? item.new_name : translation,
                            closedDateTime = item.new_Datazamknieciazlecenia?.ToString(),
                            city = item.new_Miejscowosc?.Name,
                            country = item.new_Panstwo?.Name,
                            countryId = item.new_Panstwo?.Id.ToString(),
                            street = item.new_Ulica?.Name,
                            postalCode = item.new_Kodpocztowy?.Name,
                            number = item.new_Numer,
                            distanceToCustomer = distance,
                            lat = item.new_latGeo.GetDouble(),
                            lng = item.new_lngGeo.GetDouble(),
                            phone = phone,
                            name = name,
                            lastname = lastname,
                            opinion = opinion?.NoteText,
                            issueDescription = issueAnnotation?.NoteText,
                            rating = RatingTranslator.FromCrmRating(clientOpinions?.new_Poziomzadowolenia),
                        });
                }

                return orders;
            }
        }

        /// <summary>
        /// Accept order by provider
        /// Setting flag that order waiting for payment
        /// Change order status to accepted is set in PaymentController 
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns>CrmUserBase class with CRM user identifier</returns>
        public BaseOperationResult AcceptOrder(Guid userId, Guid serviceId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();

                var serviceOrderInfo = svcContext.CreateQuery<new_z>().Where(
                    x => x.new_Informacjawysanado != null
                    && x.new_Informacjawysanado.Id == accountId
                    && x.new_InformacjawysanadofirmId != null
                    && x.new_InformacjawysanadofirmId.Id == serviceId).FirstOrDefault();

                var serviceOrder = svcContext.CreateQuery<new_zlecenieuslugi>().Where(x => x.Id == serviceId).FirstOrDefault();                

                if (serviceOrderInfo == null || serviceOrder == null)
                {
                    return new OperationResult<CrmUserBase>(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E258,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E258}", culture)
                        });
                }

                var inactiveStatuscode = new OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Inactive);

                if (serviceOrderInfo.statuscode != null && serviceOrderInfo.statuscode.Value == inactiveStatuscode.Value)
                {
                    return new OperationResult<CrmUserBase>(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E259,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E259}", culture)
                        });
                }

                if ((serviceOrderInfo.new_Potwierdzenieprzyjecia != null && serviceOrderInfo.new_Potwierdzenieprzyjecia == true)
                    || (serviceOrder.new_Potwierdzenieprzyjeciazlecenia != null && serviceOrder.new_Potwierdzenieprzyjeciazlecenia == true))
                {
                    return new OperationResult<CrmUserBase>(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E260,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E260}", culture)
                        });
                }
                else if (serviceOrder.statuscode != null
                    &&  (
                            serviceOrder.statuscode.Value == new OptionSetValue((int)OrderHelper.OrderStatus.Closed).Value)
                            || serviceOrder.statuscode.Value == new OptionSetValue((int)OrderHelper.OrderStatus.Deleted).Value
                        )
                {
                    return new OperationResult<CrmUserBase>(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E258,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E258}", culture)
                        });
                }
                                 
                serviceOrderInfo.new_Potwierdzenieprzyjecia = true;
                svcContext.UpdateObject(serviceOrderInfo);

                serviceOrder.new_Firmaprzyjmujacazlecenie = new EntityReference(Account.EntityLogicalName, accountId);
                serviceOrder.new_rozpoczeta_platnosc = true;
                serviceOrder.new_Potwierdzenieprzyjeciazlecenia = true; /////??????
                svcContext.UpdateObject(serviceOrder);

                svcContext.SaveChanges();

                var orderInfoToClose = svcContext.CreateQuery<new_z>().Where(x => x.new_InformacjawysanadofirmId != null
                    && x.new_InformacjawysanadofirmId.Id == serviceId
                    && (x.new_Potwierdzenieprzyjecia == null
                    || (x.new_Potwierdzenieprzyjecia != null && x.new_Potwierdzenieprzyjecia == false))
                    ).ToList();

                foreach (var item in orderInfoToClose)
                {
                    item.statuscode = inactiveStatuscode;
                    svcContext.UpdateObject(item);
                }

                // Skip Stripe only when either CRM fee switch is disabled.
                var contactPaymentRequired = svcContext.ContactSet
                    .Where(x => x.Id == userId)
                    .Select(x => x.new_Oplatazaprzyjeciezlecenia)
                    .FirstOrDefault() == true;
                if (!IsPaymentRequired(proxy, contactPaymentRequired, serviceOrder.new_Panstwo))
                {
                    var markOrderAsPaidResult = MarkOrderAsPaid(serviceId);
                }

                svcContext.SaveChanges();

                return new BaseOperationResult(true, new ErrorMessage { Message = serviceOrderInfo.new_Osobazglaszajaca.Id.ToString() });
            }
        }

        /// <summary>
        /// Mark order as paid
        /// Change service order status to accepted
        /// </summary>
        /// <param name="serviceId"></param>
        /// <returns>CrmUserBase class with CRM user identifier</returns>
        public OperationResult<CrmUserBase> MarkOrderAsPaid(Guid serviceId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var serviceOrder = svcContext.CreateQuery<new_zlecenieuslugi>().Where(x => x.Id == serviceId).FirstOrDefault();
                serviceOrder.new_Potwierdzenieprzyjeciazlecenia = true;

                svcContext.UpdateObject(serviceOrder);
                svcContext.SaveChanges();

                return new OperationResult<CrmUserBase>(true, null, new CrmUserBase { UserId = serviceOrder.new_Uslugazleconaprzez.Id });
            }
        }

        /// <summary>
        /// Reject order by provider
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="serviceId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public BaseOperationResult RejectOrder(Guid userId, Guid serviceId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var accountId = svcContext.CreateQuery<Account>().
                    Where(x => x.PrimaryContactId.Id == userId).OrderByDescending(x => x.CreatedOn).Select(x => x.Id).FirstOrDefault();

                var serviceOrderInfo = svcContext.CreateQuery<new_z>().Where(
                    x => x.new_Informacjawysanado != null
                    && x.new_Informacjawysanado.Id == accountId
                    && x.new_InformacjawysanadofirmId != null
                    && x.new_InformacjawysanadofirmId.Id == serviceId).FirstOrDefault();

                if (serviceOrderInfo == null)
                {
                    return new BaseOperationResult(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E258,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E258}", culture)
                        });
                }

                var inactiveStatuscode = new OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Inactive);
                if (serviceOrderInfo.statuscode != null && serviceOrderInfo.statuscode.Value == inactiveStatuscode.Value)
                {
                    return new BaseOperationResult(false,
                    new ErrorMessage
                    {
                        Code = CommonConsts.E259,
                        Message = errorCodeResources.GetString($"E{CommonConsts.E259}", culture)
                    });
                }

                var serviceOrder = svcContext.CreateQuery<new_zlecenieuslugi>().Where(x => x.Id == serviceId).FirstOrDefault();

                if (serviceOrder == null
                    ||  (serviceOrder.statuscode != null
                    &&  (
                            serviceOrder.statuscode.Value == new OptionSetValue((int)OrderHelper.OrderStatus.Closed).Value
                            || serviceOrder.statuscode.Value == new OptionSetValue((int)OrderHelper.OrderStatus.Deleted).Value
                        )
                    ))
                {
                    return new BaseOperationResult(false,
                        new ErrorMessage
                        {
                            Code = CommonConsts.E258,
                            Message = errorCodeResources.GetString($"E{CommonConsts.E258}", culture)
                        });
                }

                serviceOrderInfo.statuscode = inactiveStatuscode;

                svcContext.UpdateObject(serviceOrderInfo);
                svcContext.SaveChanges();

                var annyActiveOrderInfo = svcContext.CreateQuery<new_z>().Where(x => x.new_InformacjawysanadofirmId != null
                    && x.new_InformacjawysanadofirmId.Id == serviceId
                    && x.statuscode != null
                    && x.statuscode.Value != inactiveStatuscode.Value).FirstOrDefault();

                if (annyActiveOrderInfo == null)
                {
                        
                    serviceOrder.statuscode = new OptionSetValue((int)OrderHelper.OrderStatus.Rejected);
                    svcContext.UpdateObject(serviceOrder);
                    svcContext.SaveChanges();
                }

                return new BaseOperationResult(true);
            }
        }

        /// <summary>
        /// Get provider accepted orders
        /// </summary>
        /// <param name="userId">provider user</param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public List<ServiceOrderToTranslate> GetAcceptedOrders(Guid userId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();

                var acceptedOrders = svcContext.CreateQuery<new_zlecenieuslugi>().Where(
                                                x => x.new_Firmaprzyjmujacazlecenie != null
                                                && x.new_Firmaprzyjmujacazlecenie.Id == accountId
                                                && x.statuscode != null
                                                && x.statuscode.Value == new OptionSetValue(1).Value
                                                && x.new_Potwierdzenieprzyjeciazlecenia != null
                                                && x.new_Potwierdzenieprzyjeciazlecenia == true)

    /*
                //Guid _targetOrderId = Guid.Parse("9ef67c7c-3dad-e811-a991-0693048ad016");
                //var acceptedTargetedOrders = svcContext.CreateQuery<new_zlecenieuslugi>().Where(a => a.Id == _targetOrderId).ToList();

                var acceptedOrders = svcContext.CreateQuery<new_zlecenieuslugi>().Where(
                    x => x.new_Firmaprzyjmujacazlecenie != null
                    && x.new_Firmaprzyjmujacazlecenie.Id == accountId
                    && x.statuscode != null
                    && x.statuscode.Value == new OptionSetValue(1).Value
                    && x.new_rozpoczeta_platnosc != null
                    && x.new_rozpoczeta_platnosc == true)
                    
                    //&& x.new_Potwierdzenieprzyjeciazlecenia != null
                    //&& x.new_Potwierdzenieprzyjeciazlecenia == true)
    */
                    .OrderByDescending(x => x.new_Datarozpoczeciazlecenia)
                    .Select(x =>
                        new
                        {
                            x.Id,
                            x.new_name,
                            x.new_Datarozpoczeciazlecenia,
                            x.new_Datazakonczeniazlecenia,
                            x.new_Kodpocztowy,
                            x.new_Numer,
                            x.new_Panstwo,
                            x.new_Miejscowosc,
                            x.new_Ulica,
                            x.new_latGeo,
                            x.new_lngGeo,
                            x.new_Uslugazleconaprzez,
                            x.new_Rodzajuslugi
                        }
                    ).ToList();

                var clients = acceptedOrders.Where(x => x.new_Uslugazleconaprzez != null && x.new_Uslugazleconaprzez.Id != Guid.Empty)
                        .Select(x => x.new_Uslugazleconaprzez.Id).Distinct().ToList();

                List<ClientDetails> clientDetailsList = new List<ClientDetails>();
                if (clients.Any())
                {
                    var predicate = PredicateBuilder.New<Contact>();
                    foreach (var itemId in clients)
                    {
                        var tempGuid = itemId;
                        predicate = predicate.Or(p => p.ContactId.Value == tempGuid);
                    }

                    clientDetailsList = svcContext.ContactSet.AsExpandable().Where(predicate)
                        .Select(x => new ClientDetails
                        {
                            Name = x.FirstName,
                            Lastname = x.LastName,
                            Phone = x.MobilePhone,
                            LatGeo = x.new_latGeo,
                            LngGeo = x.new_lngGeo,
                            Id = x.Id
                        }).ToList();
                }

                var orders = new List<ServiceOrderToTranslate>();

                var companyContact = svcContext.ContactSet.Where(x => x.Id == userId).Select(x => new { x.new_latGeo, x.new_lngGeo }).FirstOrDefault();


                OptionSetValue language = GetLanguageOption(culture);
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

                foreach (var item in acceptedOrders)
                {
                    var clientDetails = clientDetailsList.FirstOrDefault(x => item.new_Uslugazleconaprzez != null && x.Id == item.new_Uslugazleconaprzez.Id);
                    string distance = string.Empty;

                    if (companyContact != null)
                    {
                        distance = GetDistance(item.new_latGeo, item.new_lngGeo, companyContact.new_latGeo, companyContact.new_lngGeo);
                    }

                    string translation = null;
                    translation = translations.Where(x => item.new_Rodzajuslugi !=null && x.Id == item.new_Rodzajuslugi.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();

                    orders.Add(
                        new ServiceOrderToTranslate
                        {
                            id = item.Id,
                            serviceId = item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Id.ToString() : string.Empty,
                            serviceName = translation == null ? item.new_name : translation,
                            startDateTime = item.new_Datarozpoczeciazlecenia?.ToString(),
                            endDateTime = item.new_Datazakonczeniazlecenia?.ToString(),
                            city = item.new_Miejscowosc?.Name,
                            country = item.new_Panstwo?.Name,
                            countryId = item.new_Panstwo?.Id.ToString(),
                            street = item.new_Ulica?.Name,
                            postalCode = item.new_Kodpocztowy?.Name,
                            number = item.new_Numer,
                            distanceToCustomer = distance,
                            lat = item.new_latGeo.GetDouble(),
                            lng = item.new_lngGeo.GetDouble(),
                            phone = clientDetails?.Phone,
                            name = clientDetails.Name,
                            lastname = clientDetails.Lastname
                        });
                }

                return orders;
            }
        }

        /// <summary>
        /// Get provider pending orders
        /// </summary>
        /// <param name="userId">provider user</param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public List<ServiceOrderToTranslate> GetPendingOrders(Guid userId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var companyContact = (from crmContact in svcContext.ContactSet
                                      where crmContact.ContactId.Value == userId
                                      select new
                                      {
                                          crmContact.new_latGeo,
                                          crmContact.new_lngGeo,
                                          crmContact.new_Oplatazaprzyjeciezlecenia,
                                      }).FirstOrDefault();
                bool contactPaymentRequired = companyContact?.new_Oplatazaprzyjeciezlecenia ?? false;

                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();


                var serviceOrderInfo = (from orderInfo in svcContext.CreateQuery<new_z>()
                                        join order in svcContext.CreateQuery<new_zlecenieuslugi>()
                                        on orderInfo.new_InformacjawysanadofirmId.Id equals order.Id
                                        where orderInfo.new_InformacjawysanadofirmId.Id != null
                                        && orderInfo.new_Informacjawysanado != null
                                        && orderInfo.new_Informacjawysanado.Id == accountId
                                        && orderInfo.new_Potwierdzenieprzyjecia != null
                                         && (orderInfo.new_Potwierdzenieprzyjecia == false
                                            || (orderInfo.new_Potwierdzenieprzyjecia == true && order.new_rozpoczeta_platnosc != null && order.new_rozpoczeta_platnosc == true))
                                        && orderInfo.statuscode != null
                                        && orderInfo.statuscode.Value == new OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Active).Value
                                        && order.statuscode != null
                                        && order.statuscode.Value == new OptionSetValue(1).Value
                                        && order.new_Potwierdzenieprzyjeciazlecenia != null
                                        && order.new_Potwierdzenieprzyjeciazlecenia == false

                                        /*
                 var serviceOrderInfo = (from orderInfo in svcContext.CreateQuery<new_z>()
                                        join order in svcContext.CreateQuery<new_zlecenieuslugi>()
                                        on orderInfo.new_InformacjawysanadofirmId.Id equals order.Id
                                        where orderInfo.new_InformacjawysanadofirmId.Id != null
                                        && orderInfo.new_Informacjawysanado != null
                                        && orderInfo.new_Informacjawysanado.Id == accountId
                                        && orderInfo.new_Potwierdzenieprzyjecia != null
                                         && (orderInfo.new_Potwierdzenieprzyjecia == false
                                            //|| (orderInfo.new_Potwierdzenieprzyjecia == true && order.new_rozpoczeta_platnosc != null && order.new_rozpoczeta_platnosc == true)
                                            )
                                        && orderInfo.statuscode != null
                                        && orderInfo.statuscode.Value == new OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Active).Value
                                        && order.statuscode != null
                                        && order.statuscode.Value == new OptionSetValue(1).Value
                                        && (order.new_Potwierdzenieprzyjeciazlecenia == null
                                        || (order.new_Potwierdzenieprzyjeciazlecenia != null && order.new_Potwierdzenieprzyjeciazlecenia == false))
                                        */
                                        select
                                        new
                                        {
                                            id = orderInfo.new_InformacjawysanadofirmId.Id,
                                            order.new_name,
                                            order.new_Datarozpoczeciazlecenia,
                                            order.new_Datazakonczeniazlecenia,
                                            order.new_Kodpocztowy,
                                            order.new_Numer,
                                            order.new_Panstwo,
                                            order.new_Miejscowosc,
                                            order.new_Ulica,
                                            order.new_latGeo,
                                            order.new_lngGeo,
                                            order.new_Uslugazleconaprzez,
                                            order.new_Rodzajuslugi,
                                            order.new_rozpoczeta_platnosc
                                        }).ToList().OrderByDescending(x => x.new_Datarozpoczeciazlecenia);

                var clients = serviceOrderInfo.Where(x => x.new_Uslugazleconaprzez != null && x.new_Uslugazleconaprzez.Id != Guid.Empty)
                    .Select(x => x.new_Uslugazleconaprzez.Id).Distinct().ToList();

                List<ClientDetails> clientDetailsList = new List<ClientDetails>();
                if (clients.Any())
                {
                    var predicate = PredicateBuilder.New<Contact>();
                    foreach (var itemId in clients)
                    {
                        var tempGuid = itemId;
                        predicate = predicate.Or(p => p.ContactId.Value == tempGuid);
                    }

                    clientDetailsList = svcContext.ContactSet.AsExpandable().Where(predicate)
                        .Select(x => new ClientDetails {
                            Name = x.FirstName,
                            Lastname = x.LastName,
                            Phone = x.MobilePhone,
                            LatGeo = x.new_latGeo,
                            LngGeo = x.new_lngGeo,
                            Id = x.Id
                        }).ToList();
                }

                var orders = new List<ServiceOrderToTranslate>();

                OptionSetValue language = GetLanguageOption(culture);
                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

                foreach (var item in serviceOrderInfo)
                {
                    var clientDetails = clientDetailsList.FirstOrDefault(x => item.new_Uslugazleconaprzez != null && x.Id == item.new_Uslugazleconaprzez.Id);
                    string distance = string.Empty;

                    if (companyContact != null)
                    {
                        distance = GetDistance(item.new_latGeo, item.new_lngGeo, companyContact.new_latGeo, companyContact.new_lngGeo);
                    }
                    try
                    {

                        string translation = null;
                        translation = translations.Where(x => item.new_Rodzajuslugi != null && x.Id == item.new_Rodzajuslugi.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();

                        orders.Add(
                            new ServiceOrderToTranslate
                            {
                                id = item.id,
                                serviceId = item.new_Rodzajuslugi != null ? item.new_Rodzajuslugi.Id.ToString() : string.Empty,
                                serviceName = translation == null? item.new_name : translation,
                                startDateTime = item.new_Datarozpoczeciazlecenia?.ToString(),
                                endDateTime = item.new_Datazakonczeniazlecenia?.ToString(),
                                city = item.new_Miejscowosc?.Name,
                                country = item.new_Panstwo?.Name,
                                countryId = item.new_Panstwo?.Id.ToString(),
                                street = item.new_Ulica?.Name,
                                postalCode = item.new_Kodpocztowy?.Name,
                                number = item?.new_Numer,
                                distanceToCustomer = distance,
                                lat = item.new_latGeo.GetDouble(),
                                lng = item.new_lngGeo.GetDouble(),
                                phone = clientDetails?.Phone,
                                name = clientDetails?.Name,
                                lastname = clientDetails?.Lastname,
                                paymentStarted = item.new_rozpoczeta_platnosc,
                                isPaymentRequired = IsPaymentRequired(proxy, contactPaymentRequired, item.new_Panstwo)
                            });
                    }
                    catch (Exception ex)
                    { }
                }

                return orders;
            }
        }

        /// <summary>
        /// Get pending order details
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="orderId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public ServiceOrderToTranslate GetPendingOrderDetails(Guid userId, Guid orderId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();

                var serviceOrderInfo = (from orderInfo in svcContext.CreateQuery<new_z>()
                                        join order in svcContext.CreateQuery<new_zlecenieuslugi>()
                                        on orderInfo.new_InformacjawysanadofirmId.Id equals order.Id
                                        where orderInfo.new_InformacjawysanadofirmId.Id != null
                                        && orderInfo.new_Informacjawysanado != null
                                        && orderInfo.new_Informacjawysanado.Id == accountId
                                        && orderInfo.new_Potwierdzenieprzyjecia != null
                                        && (orderInfo.new_Potwierdzenieprzyjecia == false
                                            || (orderInfo.new_Potwierdzenieprzyjecia == true && order.new_rozpoczeta_platnosc != null && order.new_rozpoczeta_platnosc == true))
                                        && orderInfo.statuscode != null
                                        && orderInfo.statuscode.Value == new OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Active).Value
                                        && order.statuscode != null
                                        && order.statuscode.Value == new OptionSetValue(1).Value
                                        && order.new_Potwierdzenieprzyjeciazlecenia != null
                                        && order.new_Potwierdzenieprzyjeciazlecenia == false
                                        && orderInfo.new_InformacjawysanadofirmId.Id == orderId
                                        select
                                        new
                                        {
                                            id = orderInfo.new_InformacjawysanadofirmId.Id,
                                            order.new_name,
                                            rodzajuslugiId = (order.new_Rodzajuslugi != null) ? (Guid?)order.new_Rodzajuslugi.Id : null,
                                            order.new_Datarozpoczeciazlecenia,
                                            order.new_Datazakonczeniazlecenia,
                                            order.new_Kodpocztowy,
                                            order.new_Panstwo,
                                            order.new_Miejscowosc,
                                            order.new_Ulica,
                                            order.new_Uslugazleconaprzez
                                        }
                                        ).FirstOrDefault();

                if (serviceOrderInfo == null)
                {
                    return null;
                }

                var pendingOrderDetails = new ServiceOrderToTranslate();

                var issueAnnotation = svcContext.CreateQuery<Annotation>().FirstOrDefault(
                        x => x.ObjectId.Id == orderId
                        && x.ObjectTypeCode == CommonConsts.ServiceOrderEntityName
                        && x.Subject == CommonConsts.IssueDescription);

                OptionSetValue language = GetLanguageOption(culture);
                string translation = null;

                if (serviceOrderInfo.rodzajuslugiId != null)
                {
                    translation = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value
                        && t.new_Temat != null && t.new_Temat.Id == serviceOrderInfo.rodzajuslugiId).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                }

                pendingOrderDetails.id = serviceOrderInfo.id;
                pendingOrderDetails.serviceName = translation == null? serviceOrderInfo.new_name : translation;
                pendingOrderDetails.serviceId = serviceOrderInfo.rodzajuslugiId?.ToString();
                pendingOrderDetails.startDateTime = serviceOrderInfo.new_Datarozpoczeciazlecenia?.ToString();
                pendingOrderDetails.endDateTime = serviceOrderInfo.new_Datazakonczeniazlecenia?.ToString();
                pendingOrderDetails.city = serviceOrderInfo.new_Miejscowosc?.Name;
                pendingOrderDetails.country = serviceOrderInfo.new_Panstwo?.Name;
                pendingOrderDetails.countryId = serviceOrderInfo.new_Panstwo?.Id.ToString();
                pendingOrderDetails.street = serviceOrderInfo.new_Ulica?.Name;
                pendingOrderDetails.postalCode = serviceOrderInfo.new_Kodpocztowy?.Name;
                pendingOrderDetails.issueDescription = issueAnnotation?.NoteText;
                pendingOrderDetails.customerId = serviceOrderInfo.new_Uslugazleconaprzez.Id;
                return pendingOrderDetails;
            }
        }

        /// <summary>
        /// Get accepted order details
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="orderId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public ServiceOrderToTranslate GetAcceptedOrderDetails(Guid userId, Guid orderId, CultureInfo culture)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();
               
                var acceptedOrder = svcContext.CreateQuery<new_zlecenieuslugi>().Where(
                    x => x.new_Firmaprzyjmujacazlecenie != null 
                    && x.new_Firmaprzyjmujacazlecenie.Id == accountId
                    && x.statuscode != null
                    && x.statuscode.Value == new OptionSetValue(1).Value
                    && x.new_Potwierdzenieprzyjeciazlecenia != null
                    && x.new_Potwierdzenieprzyjeciazlecenia == true
                     && x.Id == orderId)
                    .Select(x =>
                        new
                        {
                            x.Id,
                            x.new_name,
                            rodzajuslugiId = (x.new_Rodzajuslugi != null) ? (Guid?)x.new_Rodzajuslugi.Id : null,
                            x.new_Datarozpoczeciazlecenia,
                            x.new_Datazakonczeniazlecenia,
                            x.new_Kodpocztowy,
                            x.new_Numer,
                            x.new_Panstwo,
                            x.new_Miejscowosc,
                            x.new_Ulica,
                            x.new_Uslugazleconaprzez
                        }
                    ).FirstOrDefault();

                if (acceptedOrder == null)
                {
                    return null;
                }

                var acceptedOrderDetails = new ServiceOrderToTranslate();

                string phone = null;
                string name = null;
                string lastname = null;
                if (acceptedOrder.new_Uslugazleconaprzez != null)
                {
                    var clientDetails = svcContext.CreateQuery<Contact>()
                        .Where(x => x.Id == acceptedOrder.new_Uslugazleconaprzez.Id)
                        .Select(x =>
                        new
                        {
                            MobilePhone = x.MobilePhone,
                            Name = x.FirstName,
                            LastName = x.LastName
                        }).FirstOrDefault();

                    phone = clientDetails?.MobilePhone;
                    name = clientDetails?.Name;
                    lastname = clientDetails?.LastName;
                }

                var issueAnnotation = svcContext.CreateQuery<Annotation>().FirstOrDefault(
                    x => x.ObjectId.Id == orderId
                    && x.ObjectTypeCode == CommonConsts.ServiceOrderEntityName
                    && x.Subject == CommonConsts.IssueDescription);

                OptionSetValue language = GetLanguageOption(culture);

                string translation = null;

                if (acceptedOrder.rodzajuslugiId != null)
                {
                    translation = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value
                        && t.new_Temat != null && t.new_Temat.Id == acceptedOrder.rodzajuslugiId).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                }

                acceptedOrderDetails.id = acceptedOrder.Id;
                acceptedOrderDetails.serviceName = translation == null? acceptedOrder.new_name : translation;
                acceptedOrderDetails.serviceId = acceptedOrder.rodzajuslugiId?.ToString();
                acceptedOrderDetails.startDateTime = acceptedOrder.new_Datarozpoczeciazlecenia?.ToString();
                acceptedOrderDetails.endDateTime = acceptedOrder.new_Datazakonczeniazlecenia?.ToString();
                acceptedOrderDetails.city = acceptedOrder.new_Miejscowosc?.Name;
                acceptedOrderDetails.country = acceptedOrder.new_Panstwo?.Name;
                acceptedOrderDetails.countryId = acceptedOrder.new_Panstwo?.Id.ToString();
                acceptedOrderDetails.street = acceptedOrder.new_Ulica?.Name;
                acceptedOrderDetails.postalCode = acceptedOrder.new_Kodpocztowy?.Name;
                acceptedOrderDetails.phone = phone;
                acceptedOrderDetails.name = name;
                acceptedOrderDetails.lastname = lastname;
                acceptedOrderDetails.number = acceptedOrder.new_Numer;
                acceptedOrderDetails.issueDescription = issueAnnotation?.NoteText;

                return acceptedOrderDetails;
            }
        }

        /// <summary>
        /// Get order accept cost
        /// </summary>
        /// <returns></returns>
        public OrderAcceptCost GetOrderAcceptCost(Guid userId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    /*
                    var product = (from productPriceLevel in svcContext.ProductPriceLevelSet
                                    //join productSet in svcContext.ProductSet on productPriceLevel.ProductId.Id equals productSet.Id
                                    join account in svcContext.AccountSet on productPriceLevel.PriceLevelId.Id equals account.new_Cennik.Id
                                    join curency in svcContext.TransactionCurrencySet on productPriceLevel.TransactionCurrencyId.Id equals curency.Id
                                    where account.PrimaryContactId != null
                                    && account.PrimaryContactId.Id == userId
                                    //&& productSet.Name == "Akceptacja zlecenia usługi"
                                    select new {
                                        Price = productPriceLevel.Amount.Value,
                                        Currency = curency.ISOCurrencyCode
                                    }).FirstOrDefault();
                                    */
                    var products = (from productPriceLevel in svcContext.ProductPriceLevelSet
                                    join productSet in svcContext.ProductSet on productPriceLevel.ProductId.Id equals productSet.Id
                                    join account in svcContext.AccountSet on productPriceLevel.PriceLevelId.Id equals account.new_Cennik.Id
                                    join curency in svcContext.TransactionCurrencySet on productPriceLevel.TransactionCurrencyId.Id equals curency.Id
                                    where 
                                    account.PrimaryContactId.Id == userId
                                    && account.PrimaryContactId != null
                                    select new {
                                        Price = productPriceLevel.Amount.Value,
                                        Currency = curency.ISOCurrencyCode,
                                        Name = productSet.Name
                                    }).ToList();

                    foreach (var p in products)
                    {
                        if (p.Name == "Akceptacja zlecenia usługi")
                        {
                            return new OrderAcceptCost { Price = Math.Round(p.Price, 2) * 100, Currency = p.Currency };
                        }
                    }
                    return null;
                }
            }
        }

        private string GetDistance(string clinetLat, string clientLng, string providerLat, string ProviderLng)
        {
            if (clinetLat == null || clientLng == null
                || providerLat == null || ProviderLng == null)
            {
                return string.Empty;
            }

            GeoCoordinate userLocation = new GeoCoordinate(double.Parse(clinetLat), double.Parse(clientLng));

            double latGeo;
            double lngGeo;

            if (!double.TryParse(ProviderLng, out lngGeo) || !double.TryParse(providerLat, out latGeo))
            {
                return string.Empty;
            }

            GeoCoordinate companyLocation = new GeoCoordinate(latGeo, lngGeo);

            var distance = companyLocation.GetDistanceTo(userLocation) / 1000;

            return $"{distance.ToString("0.#")} km".Replace(",",".");
        }

        /// <summary>
        /// Read-only acceptance state for the checkout endpoints. A pending
        /// order belongs to the provider through its new_z info record
        /// (new_Informacjawysanado = provider account,
        /// new_InformacjawysanadofirmId = order); an order already accepted
        /// by this provider belongs through
        /// new_Firmaprzyjmujacazlecenie. Nothing is changed here, so the
        /// order is not accepted before the acceptance fee is paid.
        /// </summary>
        public AcceptanceOrderState GetAcceptanceState(Guid userId, Guid orderId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var state = new AcceptanceOrderState();

                var accountId = svcContext.CreateQuery<Account>().Where(x => x.PrimaryContactId.Id == userId)
                    .Select(x => x.Id).FirstOrDefault();
                state.AccountId = accountId;

                var serviceOrder = svcContext.CreateQuery<new_zlecenieuslugi>().Where(x => x.Id == orderId).FirstOrDefault();
                if (serviceOrder == null || accountId == Guid.Empty)
                    return state;

                state.Found = true;
                state.CountryName = serviceOrder.new_Panstwo != null ? serviceOrder.new_Panstwo.Name : null;

                var serviceOrderInfo = svcContext.CreateQuery<new_z>().Where(
                    x => x.new_Informacjawysanado != null
                    && x.new_Informacjawysanado.Id == accountId
                    && x.new_InformacjawysanadofirmId != null
                    && x.new_InformacjawysanadofirmId.Id == orderId).FirstOrDefault();

                var acceptedByThisProvider = serviceOrder.new_Firmaprzyjmujacazlecenie != null
                    && serviceOrder.new_Firmaprzyjmujacazlecenie.Id == accountId;

                state.AlreadyAccepted = acceptedByThisProvider
                    && ((serviceOrder.new_Potwierdzenieprzyjeciazlecenia != null
                            && serviceOrder.new_Potwierdzenieprzyjeciazlecenia == true)
                        || (serviceOrderInfo != null
                            && serviceOrderInfo.new_Potwierdzenieprzyjecia != null
                            && serviceOrderInfo.new_Potwierdzenieprzyjecia == true));

                state.BelongsToProvider = serviceOrderInfo != null || acceptedByThisProvider;

                var inactiveStatuscode = new OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Inactive);
                state.IsInactive = !state.AlreadyAccepted
                    && serviceOrderInfo != null
                    && serviceOrderInfo.statuscode != null
                    && serviceOrderInfo.statuscode.Value == inactiveStatuscode.Value;

                state.IsUnavailable = !state.AlreadyAccepted
                    && serviceOrder.statuscode != null
                    && (serviceOrder.statuscode.Value == new OptionSetValue((int)OrderHelper.OrderStatus.Closed).Value
                        || serviceOrder.statuscode.Value == new OptionSetValue((int)OrderHelper.OrderStatus.Deleted).Value
                        || serviceOrder.statuscode.Value == new OptionSetValue((int)OrderHelper.OrderStatus.Rejected).Value);

                var contactPaymentRequired = svcContext.ContactSet
                    .Where(x => x.Id == userId)
                    .Select(x => x.new_Oplatazaprzyjeciezlecenia)
                    .FirstOrDefault() == true;
                state.PaymentRequired = IsPaymentRequired(proxy, contactPaymentRequired, serviceOrder.new_Panstwo);

                return state;
            }
        }

        private bool IsPaymentRequired(OrganizationService proxy, bool contactPaymentRequired, EntityReference country)
        {
            if (!contactPaymentRequired || country == null)
                return false;

            var countryEntity = proxy.Retrieve(
                new_panstwo.EntityLogicalName,
                country.Id,
                new ColumnSet("new_servicefee"));

            return countryEntity.GetAttributeValue<bool?>("new_servicefee") == true;
        }

        private class ClientDetails
        {
            public Guid Id { get; set; }

            public string LatGeo { get; set; }

            public string LngGeo { get; set; }

            public string Phone { get; set; }

            public string Name { get; set;  }

            public string Lastname { get; set; }
        }
    }
}
