using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NHibernate.Criterion;

namespace RoyalApps.Repostories
{
    using Newtonsoft.Json;
    using System.Drawing;
    using System.Web;
    using RoyalApps.Repostories;
    using Xrm;
    using Microsoft.Xrm.Client;
    using Microsoft.Xrm.Client.Services;
    using Microsoft.AspNet.Identity;
    using RoyalApps.Controllers;
    using Microsoft.AspNet.Identity.EntityFramework;
    using RoyalApps.Model;
    using RoyalApps.Models;
    using RoyalApps.ViewModels.ReportsViewModel;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Metadata;
    using Microsoft.Xrm.Sdk.Messages;
    using RoyalApps.Areas.api.Repositories;
    using Microsoft.Xrm.Tooling.Connector;

    public class ReportsRepository : BaseRepository, IReportsRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;

        //Inicjalizacja repozytorium
        public ReportsRepository(ISession session)
        {
            _session = session;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        #region Zakładka awarie

        /// <summary>
        /// Lista wszystkich awarii
        /// </summary>
        /// <param name="sessionContainer">sessja</param>
        /// <returns>Lista obiektów Incident</returns>
        public IList<Incident> Failures(SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    var failureList = new List<Incident>();
                    if (sessionContainer.IsUserAdmin)
                    {
                        failureList = svcContext.IncidentSet.Where(x => x.CustomerId.Id == new Guid(sessionContainer.UserDetails.usercommunityid)).OrderByDescending(x => x.CreatedOn).ToList<Incident>(); 
                    }
                    else
                    {
                        failureList = svcContext.IncidentSet.Where(x => x.new_Kontakt.Id == new Guid(sessionContainer.UserDetails.useridcrm)).Where(x => x.CreatedOn >= Convert.ToDateTime(sessionContainer.UserPackageNarrow)).OrderByDescending(x => x.CreatedOn).ToList<Incident>(); 
                    }

                    return failureList;
                }
            }
            catch (Exception)
            {
                
                throw;
            }

        }    
        
        /// <summary>
        /// Szczegóły awarii
        /// </summary>
        /// <param name="incidentId">id awarii</param>
        /// <param name="sessionContainer">sessja</param>
        /// <returns>Incident</returns>
        public Incident FailureDetails(Guid incidentId, SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var failure = svcContext.IncidentSet.Where(x => x.Id == incidentId && x.CreatedOn >= Convert.ToDateTime(sessionContainer.UserPackageNarrow)).SingleOrDefault();

                    return failure;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Tworzenie nowego zgłoszenia w MD
        /// </summary>
        /// <param name="title">tytuł</param>
        /// <param name="description">opis</param>
        /// <param name="sessionContainer">sessja</param>
        /// <returns>bool</returns>
        public bool SendReportToMD(string title, string description, SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    Guid userIdCrmGuid = new Guid(sessionContainer.UserDetails.useridcrm);
                    Guid userCommunityId = new Guid(sessionContainer.UserDetails.usercommunityid);

                    Incident incident = new Incident();
                    incident.Title = title;
                    incident.Description = description;
         
                    // kontakt
                    CrmEntityReference locator = new CrmEntityReference { Id = userIdCrmGuid };
                    incident.new_Kontakt = locator;
                   
                    // klient
                    CrmEntityReference community = new CrmEntityReference { Id = userCommunityId, LogicalName = "account" };
                    incident.CustomerId = community;                   
                    
                    // temat
                    Guid subjectId = new Guid("785d1889-63ef-e111-8c45-984be17c9a93");
                    CrmEntityReference subject = new CrmEntityReference { Id = subjectId, LogicalName = "subject" };
                    incident.SubjectId = subject;

                    proxy.Create(incident);

                    return true;
                }
            }
            catch (Exception Ex)
            {
                throw new HttpException(Ex.Message);
            }
        }

        /// <summary>
        /// Zapisz zgłoszenia z poziomu administratora
        /// </summary>
        /// <param name="failure">awaria</param>
        /// <param name="sessionContainer">sessja</param>
        /// <returns>bool</returns>
        public bool FailureSave(FailuresViewModel failure, SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    failure.Failure.StatusCode = new OptionSetValue(3);
                    failure.Failure.PriorityCode = new OptionSetValue(2);
                    failure.Failure.new_Typzgloszenia = new OptionSetValue(100000000);
                    failure.Failure.CustomerId.LogicalName = "account";

                    // pobieramy temat awarii
                    Subject subject = GetSubject("Awaria");
                    failure.Failure.SubjectId = new EntityReference("subject", new Guid(subject.Id.ToString()));
                    
                    // ustawiamy id kontaktu
                    failure.Failure.new_Kontakt = new EntityReference("contact", new Guid(sessionContainer.UserDetails.useridcrm));
                    
                    svcContext.AddObject(failure.Failure);
                    var result = svcContext.SaveChanges();

                    return (result.Count > 0) ? true : false;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Pobieramy awarię do edycji
        /// </summary>
        /// <param name="incidentId">id awarii</param>
        /// <param name="sessionContainer">sessja</param>
        /// <returns>bool</returns>
        public bool FailureEdit(FailuresViewModel failure, SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    IOrganizationService _proxy = (IOrganizationService)proxy;

                    //failure.Failure.StatusCode = new OptionSetValue(3);
                    //failure.Failure.PriorityCode = new OptionSetValue(2);
                    failure.Failure.new_Typzgloszenia = new OptionSetValue(100000000);
                    failure.Failure.CustomerId.LogicalName = "account";

                    // pobieramy temat awarii
                    Subject subject = GetSubject("Awaria");
                    failure.Failure.SubjectId = new EntityReference("subject", new Guid(subject.Id.ToString()));

                    // ustawiamy id kontaktu
                    failure.Failure.new_Kontakt = new EntityReference("contact", new Guid(sessionContainer.UserDetails.useridcrm));

                    _proxy.Update(failure.Failure);
                    var result = svcContext.SaveChanges();

                    return (result.Count <= 0) ? true : false;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Zwaracamy obiekt temat
        /// </summary>
        /// <param name="title">tytuł tematu</param>
        /// <returns>Subject</returns>
        public Subject GetSubject(string title)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    List<Subject> subjectList = svcContext.SubjectSet.ToList();
                    Subject subject = subjectList.Where(x => x.ParentSubject.LogicalName == "subject" && x.Title == title).FirstOrDefault();

                    return subject;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Pobieramy listę elementów zadanego obiektu
        /// </summary>
        /// <param name="entityName">nazwa encji</param>
        /// <param name="attributeName">nazwa atrybutu</param>
        /// <returns>OptionSetMetadata</returns>
        public OptionSetMetadata RetrieveOptionSet(string entityName, string attributeName)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    var entityResponse = (RetrieveEntityResponse)proxy.Execute(new RetrieveEntityRequest { LogicalName = entityName, EntityFilters = EntityFilters.Attributes });
                    var entityMetadata = entityResponse.EntityMetadata;

                    for (int i = 0; i < entityMetadata.Attributes.Length; i++)
                    {
                        if (attributeName.Equals(entityMetadata.Attributes[i].LogicalName))
                        {
                            if (entityMetadata.Attributes[i].AttributeType.Value == AttributeTypeCode.Picklist)
                            {
                                var attributeMD = (PicklistAttributeMetadata) entityMetadata.Attributes[i];
                                return attributeMD.OptionSet;
                            }

                            if (entityMetadata.Attributes[i].AttributeType.Value == AttributeTypeCode.State)
                            {
                                var attributeMD = (StateAttributeMetadata)entityMetadata.Attributes[i];
                                return attributeMD.OptionSet;
                            }

                            if (entityMetadata.Attributes[i].AttributeType.Value == AttributeTypeCode.Status)
                            {
                                var attributeMD = (StatusAttributeMetadata)entityMetadata.Attributes[i];
                                return attributeMD.OptionSet;
                            }
                        }
                    }
                    return null;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion 

        #region Rejestracja odczytu awarii w MD

        /// <summary>
        /// Rejestracja kliknięcia szczegółów awarii w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="failure">awaria</param>
        public void RegistrationShowFailureToMD(SessionContainer sessionContainer, Incident failure)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_Odczyt Odczyt = new new_Odczyt
                    {
                        new_name = "Zgłoszenie awari",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000006),
                        new_Numer = failure.Title
                    };

                    svcContext.AddObject(Odczyt);
                    svcContext.SaveChanges();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Rejestracja kliknięcia drukowania szczegółów awarii w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="failure">awaria</param>
        public void RegistrationPrintFailureMD(SessionContainer sessionContainer, Incident failure)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_wydruk Print = new new_wydruk
                    {
                        new_name = "Wydruk Awarii",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000007),
                        new_Datautworzeniadokumentu = DateTime.Now,
                        new_Numer = failure.Title
                    };

                    svcContext.AddObject(Print);
                    svcContext.SaveChanges();
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion
    }
}