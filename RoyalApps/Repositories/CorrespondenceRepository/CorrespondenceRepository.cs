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
    using RoyalApps.ViewModels.CorrespondenceViewModel;
    using Microsoft.Xrm.Sdk;
    using NHibernate.Util;
    using RoyalApps.Areas.api.Repositories;
    using Microsoft.Xrm.Tooling.Connector;

    public class CorrespondenceRepository : BaseRepository, ICorrespondenceRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;

        //Inicjalizacja repozytorium
        public CorrespondenceRepository(ISession session)
        {
            _session = session;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        #region zakładka email

        /// <summary>
        /// Lista emaili
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Lista obiektów Email</returns>
        public IList<Email> CorrespondenceEmail(SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                List<Email> list = new List<Email>();

                if (sessionContainer.IsUserAdmin == true)
                {                    
                    // pobranie kontaktów wspólnoty które są na liście w CRM (czyli takie, które mają przypisany budynek)
                    svcContext.ContactSet.Where(x => x.AccountId.Id == sessionContainer.ChosenCommunity.Id && x.new_Budynek1 != null).ForEach(y =>             
                    {
                        // dodanie e-mailów do listy
                        list.AddRange(svcContext.EmailSet.Where(x => x.new_kontaktemailId.Id == y.ContactId).ToList());
                    });
                }
                else
                {
                    list = svcContext.EmailSet.Where(x => x.ToRecipients == sessionContainer.UserDetails.useremail + ";" && x.CreatedOn >= sessionContainer.UserPackageNarrow).OrderByDescending(x => x.CreatedOn).ToList<Email>();
                }

                return list;
            }
        }

        /// <summary>
        /// Szczegóły emaila
        /// </summary>
        /// <param name="id">id emaila</param>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>Email</returns>
        public Email CorrespondenceEmailDetails(Guid id, SessionContainer sessionContainer)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;

            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);

                var correspondenceEmailDetails = svcContext.EmailSet.Where(x => x.Id == id && x.CreatedOn >= sessionContainer.UserPackageNarrow).SingleOrDefault();

                return correspondenceEmailDetails;
            }
        }

        /// <summary>
        /// Wysłanie/Zapisanie emaila z poziomu konta administratora
        /// </summary>
        /// <param name="email">obiekt email</param>
        /// <param name="sessionContainer">sesja</param>
        /// <returns>bool</returns>
        public bool EmailSand(EmailViewModel email, SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // ustawienie osoby dotyczy
                    email.CorrespondenceEmail.RegardingObjectId = new CrmEntityReference("contact", new Guid(sessionContainer.UserDetails.useridcrm));

                    // ustawienie osoby od
                    var from = new ActivityParty
                    {
                        PartyId = new EntityReference("contact", new Guid(sessionContainer.UserDetails.useridcrm)),
                    };
                    email.CorrespondenceEmail.From = new ActivityParty[] { from };

                    //ustawienei osoby do
                    var to = new ActivityParty
                    {
                        PartyId = new EntityReference("account", sessionContainer.ChosenCommunity.Id),
                    };
                    email.CorrespondenceEmail.To = new ActivityParty[] { to };

                    svcContext.AddObject(email.CorrespondenceEmail);
                    var result = svcContext.SaveChanges();

                    return (result.Count > 0) ? true : false;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

        #region rejestracja odczytu emaila w MD

        /// <summary>
        /// Rejestracja kliknięcia szczegółów maila w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="email">email</param>
        public void RegistrationShowEMailToMD(SessionContainer sessionContainer, Email email)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_Odczyt Odczyt = new new_Odczyt
                    {
                        new_name = "Odczyt email",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000004),
                        new_Numer = email.Subject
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
        /// Rejestracja kliknięcia drukowania szczegółów maila w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="email">email</param>
        public void RegistrationPrintEmailMD(SessionContainer sessionContainer, Email email)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_wydruk Print = new new_wydruk
                    {
                        new_name = "Wydruk Email",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000005),
                        new_Datautworzeniadokumentu = DateTime.Now,
                        new_Numer = email.Subject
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