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
    using RoyalApps.ViewModels.DocumentsViewModel;
    using Microsoft.Xrm.Sdk;
    using RoyalApps.Areas.api.Repositories;
    using Microsoft.Xrm.Tooling.Connector;

    public class DocumentsRepository : BaseRepository, IDocumentsRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;

        //Inicjalizacja repozytorium
        public DocumentsRepository(ISession session)
        {
            _session = session;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        #region Zakładka ogłoszenia

        /// <summary>
        /// Metoda pobierająca wszystkie ogłoszenia wspólnoty zalogowanego użytkownika
        /// </summary>
        /// <param name="sessionContainer">sessja</param>
        /// <returns>Lista obiektów new_ogoszenia</returns>
        public IList<new_ogoszenia> Ads(SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Guid userCommunityId = new Guid(sessionContainer.UserDetails.usercommunityid);    
            
                    var adsList = new List<new_ogoszenia>();
                    if(sessionContainer.IsUserAdmin) 
                    {
                        // zapytanie dla admina
                        adsList = svcContext.new_ogoszeniaSet.Where(x => x.new_Klient.Id == userCommunityId).OrderByDescending(x => x.CreatedOn).ToList<new_ogoszenia>();
                    }
                    else 
                    {
                        // zapytanie dla użytkownika
                        adsList = svcContext.new_ogoszeniaSet.Where(x => x.new_Klient.Id == userCommunityId && x.CreatedOn >= Convert.ToDateTime(sessionContainer.UserPackageNarrow)).OrderByDescending(x => x.CreatedOn).ToList<new_ogoszenia>();
                    }

                    return adsList;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Metoda pobierającaszczegóły ogłoszenia
        /// </summary>
        /// <param name="id">id ogłoszenia</param>
        /// <param name="sessionContainer">sessja</param>
        /// <returns>new_ogoszenia</returns>
        public new_ogoszenia AdDetails(Guid id, SessionContainer sessionContainer)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    var details = svcContext.new_ogoszeniaSet.Where(x => x.Id == id && x.CreatedOn >= Convert.ToDateTime(sessionContainer.UserPackageNarrow)).SingleOrDefault();

                    return details;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Zapis ogłoszenia
        /// </summary>
        /// <param name="ad">Ogłoszenie</param>
        /// <returns>bool</returns>
        public bool AdSave(AddsViewModel ad)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // uzupełniamy brakujące pola
                    ad.AdDetails.new_Typogoszenia = new OptionSetValue(100000000);
                    ad.AdDetails.statuscode = new OptionSetValue(1);

                    svcContext.AddObject(ad.AdDetails);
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
        /// Zapis edycji ogłoszenia
        /// </summary>
        /// <param name="ad">Ogłoszenie</param>
        /// <returns>bool</returns>
        public bool AdEdit(AddsViewModel ad)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    IOrganizationService _proxy = (IOrganizationService)proxy;

                    _proxy.Update(ad.AdDetails);  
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

        #region Rejestracja odczytu/wydruku ogłoszenia w MD

        /// <summary>
        /// Rejestracja kliknięcia szczegółów ogłoszenia w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="ads">ogłoszenie</param>
        public void RegistrationShowAdToMD(SessionContainer sessionContainer, new_ogoszenia ads)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_Odczyt Odczyt = new new_Odczyt
                    {
                        new_name = "Odczyt ogłoszenia",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000010),
                        new_Numer = ads.new_name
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
        /// Rejestracja kliknięcia drukowania szczegółów ogłoszenia w MD
        /// </summary>
        /// <param name="sessionContainer">sesja</param>
        /// <param name="ads">ogłoszenie</param>
        public void RegistrationPrintAdMD(SessionContainer sessionContainer, new_ogoszenia ads)
        {
            try
            {
                CrmServiceClient connection = Connection;

                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    new_wydruk Print = new new_wydruk
                    {
                        new_name = "Wydruk ogłoszeznia",
                        new_Kontakt = new EntityReference("new_kontakt", sessionContainer.Contact[0].Id),
                        new_Typdokumentu = new OptionSetValue(100000010),
                        new_Datautworzeniadokumentu = DateTime.Now,
                        new_Numer = ads.new_name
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