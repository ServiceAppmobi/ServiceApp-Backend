using NHibernate;
using NHibernate.Linq;
using System;
using System.Linq;
using Xrm;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using RoyalApps.Model;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Messages;
using RoyalApps.Areas.api.Repositories;
using System.Collections.Generic;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.api.Models.MarketingModel;
using RoyalApps.Areas.api.Helpers;
using System.Globalization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Microsoft.Xrm.Tooling.Connector;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// HomeApiRepository
    /// </summary>
    public class HomeApiRepository : BaseRepository, IHomeApiRepository
    {
        private readonly ISession session;

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="session"></param>
        public HomeApiRepository(ISession session)
        {
            this.session = session;
        }

        public IList<MarketingAudienceContact> GetMarketingAudience()
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
            {
                // Export only active ServiceApp customer/provider contacts. Other CRM contacts
                // (property managers, tenants, board members, etc.) are not campaign leads.
                var contacts = svcContext.ContactSet
                    .Where(x => x.StatusCode.Equals("1") && x.new_Stanowisko != null &&
                        (x.new_Stanowisko.Value == 100000009 || x.new_Stanowisko.Value == 100000006))
                    .ToList();

                var countryIds = contacts
                    .Where(x => x.new_Kraj != null)
                    .Select(x => x.new_Kraj.Id)
                    .Distinct()
                    .ToList();
                var countries = svcContext.new_panstwoSet
                    .Where(x => countryIds.Contains(x.Id))
                    .Select(x => new
                    {
                        x.Id,
                        Name = x.new_name,
                        Prefix = x.new_Prefix == null ? string.Empty : x.new_Prefix.Name
                    })
                    .ToList();

                var deviceRows = svcContext.CreateQuery<new_urzadzenia>()
                    .Where(x => x.statuscode.Value == 1 && x.new_Kontakt != null && x.new_Systemoperacyjny != null)
                    .Select(x => new { ContactId = x.new_Kontakt.Id, Platform = x.new_Systemoperacyjny.Value })
                    .ToList();
                var platformsByContact = deviceRows.GroupBy(x => x.ContactId)
                    .ToDictionary(g => g.Key, g => g.Select(x => PlatformName(x.Platform)).Where(x => x != "Unknown").Distinct().ToList());
                var contactServices = svcContext.new_swiadczona_usugaSet
                    .Where(x => x.new_Klient != null && x.new_swiadczona_usluga != null)
                    .ToList()
                    .Where(x => x.new_Klient.LogicalName == Contact.EntityLogicalName)
                    .GroupBy(x => x.new_Klient.Id)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.new_swiadczona_usluga.Id).Distinct().ToList());
                var serviceIds = new HashSet<Guid>(contactServices.Values.SelectMany(x => x));
                const int englishLanguage = 100000001;
                var englishServiceNames = svcContext.new_tematy_tlumaczeniaSet
                    .Where(x => x.new_Jezyk.Value == englishLanguage && x.new_Temat != null)
                    .Select(x => new { Id = x.new_Temat.Id, Name = x.new_Tlumaczenie })
                    .ToList()
                    .Where(x => serviceIds.Contains(x.Id) && !string.IsNullOrWhiteSpace(x.Name))
                    .GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().Name);

                return contacts.Select(contact =>
                {
                    var country = contact.new_Kraj == null
                        ? null
                        : countries.FirstOrDefault(x => x.Id == contact.new_Kraj.Id);
                    var prefix = country != null ? country.Prefix : string.Empty;
                    var normalizedPhone = string.Empty;
                    var platforms = platformsByContact.ContainsKey(contact.Id) ? platformsByContact[contact.Id] : new List<string>();
                    var providedServiceIds = contactServices.ContainsKey(contact.Id) ? contactServices[contact.Id] : new List<Guid>();
                    var providedServices = providedServiceIds.Where(id => englishServiceNames.ContainsKey(id)).Select(id => englishServiceNames[id]).Distinct().ToList();
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(contact.MobilePhone) && (!string.IsNullOrWhiteSpace(prefix) || contact.MobilePhone.TrimStart().StartsWith("+", StringComparison.Ordinal) || contact.MobilePhone.TrimStart().StartsWith("00", StringComparison.Ordinal)))
                        {
                            var candidate = PhoneNumberHelper.Normalize(contact.MobilePhone, prefix);
                            if (System.Text.RegularExpressions.Regex.IsMatch(candidate ?? string.Empty, @"^\\+[1-9]\\d{7,14}$"))
                                normalizedPhone = candidate;
                        }
                    }
                    catch
                    {
                        // Invalid/missing phone numbers are excluded from WhatsApp sync.
                    }

                    return new MarketingAudienceContact
                    {
                        contact_id = contact.Id.ToString(),
                        phone = normalizedPhone,
                        phone_country_code = string.IsNullOrWhiteSpace(prefix) ? string.Empty : "+" + System.Text.RegularExpressions.Regex.Replace(prefix, @"\D", string.Empty),
                        first_name = contact.FirstName ?? string.Empty,
                        role = contact.new_Stanowisko.Value == 100000006 ? "provider" : "customer",
                        country = country != null ? country.Name : string.Empty,
                        city = contact.new_Miejscowosc != null ? contact.new_Miejscowosc.Name : string.Empty,
                        app_installed = true,
                        app_registered = true,
                        device_platform = platforms.Count == 0 ? "Unknown" : string.Join(",", platforms),
                        device_platforms = platforms,
                        provided_services = providedServices,
                        provided_service_ids = providedServiceIds.Select(x => x.ToString()).ToList()
                    };
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.phone))
                .ToList();
            }
        }

        /// <summary>
        /// Copy each provider's existing Account service catalogue links onto the matching Contact.
        /// The Contact link is the canonical association requested by the ServiceApp CRM workflow.
        /// </summary>
        public int SyncProviderServicesToContacts()
        {
            using (OrganizationService proxy = new OrganizationService(Connection))
            using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
            {
                var providers = svcContext.ContactSet
                    .Where(x => x.new_Stanowisko != null && x.new_Stanowisko.Value == 100000006)
                    .ToList();
                var providerIds = new HashSet<Guid>(providers.Select(x => x.Id));
                var accounts = svcContext.AccountSet
                    .Where(x => x.PrimaryContactId != null)
                    .ToList()
                    .Where(x => providerIds.Contains(x.PrimaryContactId.Id))
                    .ToList();
                var links = svcContext.new_swiadczona_usugaSet
                    .Where(x => x.new_Klient != null && x.new_swiadczona_usluga != null)
                    .ToList();

                // A Contact can be linked to more than one Account. Merge all Account
                // selections first so one Account cannot remove another Account's services.
                var expectedServicesByContact = accounts
                    .GroupBy(account => account.PrimaryContactId.Id)
                    .ToDictionary(
                        group => group.Key,
                        group => new HashSet<Guid>(links
                            .Where(link => link.new_Klient.LogicalName == Account.EntityLogicalName &&
                                group.Any(account => account.Id == link.new_Klient.Id))
                            .Select(link => link.new_swiadczona_usluga.Id)));

                int created = 0;
                int deleted = 0;

                foreach (var provider in providers)
                {
                    if (!expectedServicesByContact.ContainsKey(provider.Id))
                        continue;

                    var expectedServiceIds = expectedServicesByContact[provider.Id];
                    var contactLinks = links
                        .Where(x => x.new_Klient.LogicalName == Contact.EntityLogicalName && x.new_Klient.Id == provider.Id)
                        .ToList();
                    var existingContactServiceIds = new HashSet<Guid>(contactLinks.Select(x => x.new_swiadczona_usluga.Id));

                    // Account selections are authoritative. Remove stale Contact associations
                    // when a provider removes a service from their profile.
                    foreach (var staleLink in contactLinks.Where(x => !expectedServiceIds.Contains(x.new_swiadczona_usluga.Id)))
                    {
                        svcContext.DeleteObject(staleLink);
                        deleted++;
                    }

                    foreach (var serviceId in expectedServiceIds)
                    {
                        if (existingContactServiceIds.Contains(serviceId))
                            continue;

                        var contactService = new new_swiadczona_usuga
                        {
                            new_Klient = new EntityReference(Contact.EntityLogicalName, provider.Id),
                            new_swiadczona_usluga = new EntityReference(Subject.EntityLogicalName, serviceId)
                        };
                        svcContext.AddObject(contactService);
                        created++;
                    }
                }

                if (created > 0 || deleted > 0)
                    svcContext.SaveChanges();
                return created;
            }
        }

        /// <summary>
        /// Export all CRM Contacts and Leads with device platform information from the
        /// existing new_urzadzenia registrations. Leads inherit a platform only when linked
        /// to a Contact or matched by the same normalized phone number.
        /// </summary>
        public IList<MarketingCrmRecord> GetMarketingCrmRecords()
        {
            using (OrganizationService proxy = new OrganizationService(Connection))
            using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
            {
                var contacts = svcContext.ContactSet.ToList();
                var deviceRows = svcContext.CreateQuery<new_urzadzenia>()
                    .Where(x => x.statuscode.Value == 1 && x.new_Kontakt != null && x.new_Systemoperacyjny != null)
                    .Select(x => new { ContactId = x.new_Kontakt.Id, Platform = x.new_Systemoperacyjny.Value })
                    .ToList();

                var registeredContactIds = new HashSet<Guid>(contacts.Where(x => x.new_Stanowisko != null &&
                    (x.new_Stanowisko.Value == 100000009 || x.new_Stanowisko.Value == 100000006)).Select(x => x.Id));
                var platformsByContact = deviceRows
                    .GroupBy(x => x.ContactId)
                    .ToDictionary(g => g.Key, g => g.Select(x => PlatformName(x.Platform)).Where(x => x != "Unknown").Distinct().ToList());
                // A Lead may inherit Contact device data by phone only when exactly one
                // Contact has those digits. Ambiguous phone numbers remain unmatched.
                var contactIdByPhone = contacts
                    .Select(contact => new { Contact = contact, Key = DigitsOnly(contact.MobilePhone) })
                    .Where(x => x.Key.Length >= 8)
                    .GroupBy(x => x.Key)
                    .Where(group => group.Count() == 1)
                    .ToDictionary(group => group.Key, group => group.First().Contact.Id);

                var links = svcContext.new_swiadczona_usugaSet
                    .Where(x => x.new_Klient != null && x.new_swiadczona_usluga != null)
                    .ToList();
                var subjectIds = new HashSet<Guid>(links
                    .Where(x => x.new_Klient.LogicalName == Contact.EntityLogicalName)
                    .Select(x => x.new_swiadczona_usluga.Id));
                const int englishLanguage = 100000001;
                var translations = svcContext.new_tematy_tlumaczeniaSet
                    .Where(x => x.new_Jezyk.Value == englishLanguage && x.new_Temat != null)
                    .Select(x => new { Id = x.new_Temat.Id, Name = x.new_Tlumaczenie })
                    .ToList();

                var serviceNamesById = translations
                    .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                    .GroupBy(x => x.Id)
                    .ToDictionary(g => g.Key, g => g.First().Name);
                var contactServices = new Dictionary<Guid, List<Guid>>();
                foreach (var link in links.Where(x => x.new_Klient.LogicalName == Contact.EntityLogicalName))
                {
                    if (!contactServices.ContainsKey(link.new_Klient.Id))
                        contactServices[link.new_Klient.Id] = new List<Guid>();
                    if (!contactServices[link.new_Klient.Id].Contains(link.new_swiadczona_usluga.Id))
                        contactServices[link.new_Klient.Id].Add(link.new_swiadczona_usluga.Id);
                }

                var records = new List<MarketingCrmRecord>();
                foreach (var contact in contacts)
                {
                    var platforms = platformsByContact.ContainsKey(contact.Id)
                        ? platformsByContact[contact.Id]
                        : new List<string>();
                    var serviceIds = contactServices.ContainsKey(contact.Id)
                        ? contactServices[contact.Id]
                        : new List<Guid>();
                    var englishServices = serviceIds
                        .Where(id => serviceNamesById.ContainsKey(id))
                        .Select(id => serviceNamesById[id])
                        .Distinct()
                        .ToList();

                    records.Add(new MarketingCrmRecord
                    {
                        entity_name = "contact",
                        record_id = contact.Id.ToString(),
                        phone = contact.MobilePhone ?? string.Empty,
                        first_name = contact.FirstName ?? string.Empty,
                        last_name = contact.LastName ?? string.Empty,
                        email = contact.EMailAddress1 ?? string.Empty,
                        country = contact.new_Kraj != null ? contact.new_Kraj.Name : string.Empty,
                        city = contact.new_Miejscowosc != null ? contact.new_Miejscowosc.Name : string.Empty,
                        device_platform = platforms.Count == 0 ? "Unknown" : string.Join(",", platforms),
                        device_platforms = platforms,
                        provided_services = englishServices,
                        provided_service_ids = serviceIds.Select(x => x.ToString()).ToList(),
                        app_registered = contact.new_Stanowisko != null &&
                            (contact.new_Stanowisko.Value == 100000009 || contact.new_Stanowisko.Value == 100000006)
                    });
                }

                var leadQuery = new QueryExpression("lead")
                {
                    ColumnSet = new ColumnSet("leadid", "firstname", "lastname", "mobilephone", "emailaddress1",
                        "address1_country", "address1_city", "parentcontactid"),
                    PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 }
                };
                EntityCollection leadPage;
                do
                {
                    leadPage = proxy.RetrieveMultiple(leadQuery);
                    foreach (var lead in leadPage.Entities)
                    {
                        var phone = lead.Contains("mobilephone") ? lead.GetAttributeValue<string>("mobilephone") : string.Empty;
                        Guid linkedContactId = Guid.Empty;
                        if (lead.Contains("parentcontactid"))
                            linkedContactId = lead.GetAttributeValue<EntityReference>("parentcontactid").Id;
                        else
                        {
                            var phoneKey = DigitsOnly(phone);
                            if (phoneKey.Length >= 8 && contactIdByPhone.ContainsKey(phoneKey))
                                linkedContactId = contactIdByPhone[phoneKey];
                        }
                        var platforms = linkedContactId != Guid.Empty && platformsByContact.ContainsKey(linkedContactId)
                            ? platformsByContact[linkedContactId]
                            : new List<string>();
                        records.Add(new MarketingCrmRecord
                        {
                            entity_name = "lead",
                            record_id = lead.Id.ToString(),
                            phone = phone,
                            first_name = lead.Contains("firstname") ? lead.GetAttributeValue<string>("firstname") : string.Empty,
                            last_name = lead.Contains("lastname") ? lead.GetAttributeValue<string>("lastname") : string.Empty,
                            email = lead.Contains("emailaddress1") ? lead.GetAttributeValue<string>("emailaddress1") : string.Empty,
                            country = lead.Contains("address1_country") ? lead.GetAttributeValue<string>("address1_country") : string.Empty,
                            city = lead.Contains("address1_city") ? lead.GetAttributeValue<string>("address1_city") : string.Empty,
                            device_platform = platforms.Count == 0 ? "Unknown" : string.Join(",", platforms),
                            device_platforms = platforms,
                            provided_services = new List<string>(),
                            provided_service_ids = new List<string>(),
                            app_registered = linkedContactId != Guid.Empty && registeredContactIds.Contains(linkedContactId)
                        });
                    }
                    if (leadPage.MoreRecords)
                    {
                        leadQuery.PageInfo.PageNumber++;
                        leadQuery.PageInfo.PagingCookie = leadPage.PagingCookie;
                    }
                } while (leadPage.MoreRecords);

                return records;
            }
        }

        private static string PlatformName(int value)
        {
            if (value == 100000001) return "Android";
            if (value == 100000000) return "iOS";
            if (value == 1000000002) return "Windows";
            return "Unknown";
        }

        private static string DigitsOnly(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : System.Text.RegularExpressions.Regex.Replace(value, @"\D", string.Empty);
        }

        public Contact GetContactByAppId(string username)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                return svcContext.ContactSet.Where(x => x.MiddleName == username).FirstOrDefault();
            }
        }

        /// <summary>
        /// Get CRM contact details
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        public Contact GetContact(Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                return svcContext.ContactSet.Where(x => x.Id == userCrmId).FirstOrDefault();
            }
        }

        /// <summary>
        /// Get account details using CRM user identifier
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        public Account GetAccountByCrmUser(Guid userCrmId)
        {
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                return svcContext.AccountSet.Where(x => x.PrimaryContactId.Id == userCrmId).FirstOrDefault();
            }
        }

        /// <summary>
        /// Pobranie szczegółowych infromacji na temat zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">ID użytkownika w CRM</param>
        /// <returns>AspNetUserDetails</returns>
        public Aspnetuserdetails LoggedUserDetails(string loggedUserId)
        {
            //CrmServiceClient connection = GetConnection();
            //using (OrganizationService proxy = new OrganizationService(connection))
            //{
            //    XrmServiceContext svcContext = new XrmServiceContext(proxy);
            //    return session.Query<Aspnetuserdetails>().Where(x => x.userid == loggedUserId).FirstOrDefault();
            //}
            return session.Query<Aspnetuserdetails>()
                .SingleOrDefault(x => x.userid == loggedUserId);
        }

        /// <summary>
        /// Get available failure subjects
        /// </summary>
        /// <param name="culture"></param>
        /// <returns></returns>
        public IEnumerable<FailureSubject> GetFailureSubjects(CultureInfo culture)
        {
            
            List<FailureSubject> subjectList = new List<FailureSubject>();

            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                using (XrmServiceContext svcContext = new XrmServiceContext(proxy))
                {
                    subjectList = FailureSabjects(culture, svcContext);
                }
            }

            return subjectList;
        }

        public List<FailureSubject> FailureSabjects(CultureInfo culture, XrmServiceContext svcContext)
        {
            Guid subjectId = new Guid("785d1889-63ef-e111-8c45-984be17c9a93");
            var result = new List<FailureSubject>();
            OptionSetValue language = GetLanguageOption(culture);
            var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();

            var subjects = (from item in svcContext.SubjectSet
                            where item.ParentSubject.Id == subjectId
                            select new
                            {
                                item.Id,
                                item.Title
                            }).ToList();

            foreach (var item in subjects)
            {
                string translation = null;
                translation = translations.Where(x => x.Id == item.Id).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                result.Add(new FailureSubject { Id = item.Id, Title = translation == null ? item.Title : translation });
            }
            return result;
        }

        /// <summary>
        /// Get option set
        /// </summary>
        /// <param name="entityName"></param>
        /// <param name="attributeName"></param>
        /// <returns></returns>
        public OptionSetMetadata RetrieveOptionSet(string entityName, string attributeName)
        {
            CrmServiceClient connection = Connection;

            using (OrganizationService proxy = new OrganizationService(connection))
            {
                var entityResponse = (RetrieveEntityResponse)proxy.Execute(
                    new RetrieveEntityRequest { LogicalName = entityName, EntityFilters = EntityFilters.Attributes });

                var entityMetadata = entityResponse.EntityMetadata;

                for (int i = 0; i < entityMetadata.Attributes.Length; i++)
                {
                    if (attributeName.Equals(entityMetadata.Attributes[i].LogicalName))
                    {
                        if (entityMetadata.Attributes[i].AttributeType.Value == AttributeTypeCode.Picklist)
                        {
                            var attributeMD = (PicklistAttributeMetadata)
                                entityMetadata.Attributes[i];
                            return attributeMD.OptionSet;
                        }

                        if (entityMetadata.Attributes[i].AttributeType.Value == AttributeTypeCode.State)
                        {
                            var attributeMD = (StateAttributeMetadata)entityMetadata.Attributes[i];
                            return attributeMD.OptionSet;
                        }
                    }
                }

                return null;
            }
        }

        /// <summary>
        /// Get provided services
        /// </summary>
        /// <param name="crmUserId"></param>
        /// <param name="culture"></param>
        public IEnumerable<ServiceIdModel> GetProvidedServices(Guid crmUserId, CultureInfo culture) {

            List<ServiceIdModel> providedServices = null;

            OptionSetValue language = GetLanguageOption(culture);

            using (OrganizationService proxy = new OrganizationService(Connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var providedServicesList = (from providedService in svcContext.new_swiadczona_usugaSet
                                        join company in svcContext.AccountSet
                                            on providedService.new_Klient.Id equals company.Id  
                                        join subject in svcContext.SubjectSet
                                            on providedService.new_swiadczona_usluga.Id equals subject.Id
                                            where company.PrimaryContactId.Id == crmUserId
                                        select new
                                        {
                                            subjectId = subject.SubjectId,
                                            name = subject.Title
                                        }).ToList();

                providedServices = providedServicesList.Select(x => new ServiceIdModel { name = x.name, serviceId = x.subjectId.Value }).ToList();

                var translations = svcContext.new_tematy_tlumaczeniaSet.Where(t => t.new_Jezyk.Value == language.Value && t.new_Temat != null).Select(x => new { x.new_Temat.Id, x.new_Tlumaczenie }).ToList();
                foreach (var item in providedServices)
                {
                    string translation = null;
                    translation = translations.Where(x => x.Id == item.serviceId).Select(x => x.new_Tlumaczenie).FirstOrDefault();
                    item.name = translation == null ? item.name : translation;
                }
            }

            return providedServices;
        }

        /// <summary>
        /// Get country identifier bycode
        /// </summary>
        /// <param name="code"></param>
        /// <returns></returns>
        public Guid? GetCountryIdByCode(string code)
        {
            Guid? countryId = null;

            using (OrganizationService proxy = new OrganizationService(Connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                countryId = svcContext.new_panstwoSet.Where(x => x.new_KodPanstwa == code).Select(x => x.Id).FirstOrDefault();
            }

            return countryId;
        }
    }
}