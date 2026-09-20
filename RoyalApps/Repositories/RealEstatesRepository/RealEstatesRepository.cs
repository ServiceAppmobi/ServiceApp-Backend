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
    using NHibernate.Util;
    using RoyalApps.Areas.api.Repositories;
    using Microsoft.Xrm.Tooling.Connector;

    public class RealEstatesRepository : BaseRepository, IRealEstatesRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;

        //Inicjalizacja repozytorium
        public RealEstatesRepository(ISession session)
        {
            _session = session;
            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
        }

        /// <summary>
        /// Pobieranie danych o zalogowanym użytkowniku
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika</param>
        /// <returns>Lista obiektów Contact</returns>
        public IList<Contact> AccountInformation(string loggedUserId)
        {
            SystemUser systemUser = new SystemUser();
            CrmServiceClient connection = Connection;
            using (OrganizationService proxy = new OrganizationService(connection))
            {
                XrmServiceContext svcContext = new XrmServiceContext(proxy);
                Guid userIdCrm = new Guid(loggedUserId);
                var list = svcContext.ContactSet.Where(x => x.Id == userIdCrm).ToList<Contact>();
                return list;
            }
        }
        /// <summary>
        /// Metoda pobierająca wszystkie piwnice zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika</param>
        /// <returns>Lista obiektów new_piwnica</returns>
        public IList<new_piwnica> Basements(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    var loggedUserId = sessionContainer.UserDetails.useridcrm;
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Guid userIdCrm = new Guid(loggedUserId);
                
                    List<new_piwnica> list = new List<new_piwnica>();

                
                    if (sessionContainer.IsUserAdmin == true)
                    {
                        // pobranie listy budynków
                        svcContext.new_budynekSet.Where(x => x.new_account_new_budynek_Wsplnota.AccountId == sessionContainer.ChosenCommunity.AccountId).ForEach(y =>
                        {
                            if (y != null)
                            {
                                // dodanie piwnic każdego budynku do listy
                                list.AddRange(svcContext.new_piwnicaSet.Where(x => x.new_Budynek.Id == y.Id).ToList().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList());
                            }
                        });
                    }
                    else
                    {
                        list = svcContext.new_piwnicaSet.Where(x => x.new_Wlasciciel1.Id == userIdCrm || x.new_wlasciciel2.Id == userIdCrm || x.new_Wlasciciel3.Id == userIdCrm || x.new_Najemca.Id == userIdCrm).ToList<new_piwnica>();
                    }
                
                    return list;
                }   
            }
            catch (Exception)
            {
                
                throw;
            }       
        }
       
        /// <summary>
        /// Metoda pobierająca wszystkie mieszkania zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika przypisane w CRM</param>
        /// <returns>Lista obiektów new_lokal</returns>
        public IList<new_lokal> Locals(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    var loggedUserId = sessionContainer.UserDetails.useridcrm;
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Guid userIdCrm = new Guid(loggedUserId);

                    IList<new_lokal> list;// = new List<new_lokal>();

                    if (sessionContainer.IsUserAdmin == true)
                    {
                        list = svcContext.new_lokalSet.Where(x => x.new_account_new_lokal_Wsplnota.AccountId == sessionContainer.ChosenCommunity.Id).ToList<new_lokal>().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList();
                    }
                    else
                    {
                        list = svcContext.new_lokalSet.Where(x => x.new_wasciciel.Id == userIdCrm || x.new_Wlasciciel.Id == userIdCrm || x.new_wlasciciel2.Id == userIdCrm || x.new_wasciciel3.Id == userIdCrm || x.new_Najemca1.Id == userIdCrm).ToList<new_lokal>();
                    }
                
                    return list;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }
        
        /// <summary>
        /// Metoda pobierająca wszystkie garaże zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika przypisane w CRM</param>
        /// <returns>Lista obiektów new_garaz</returns>
        public IList<new_garaz> Garages(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    var loggedUserId = sessionContainer.UserDetails.useridcrm;
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Guid userIdCrm = new Guid(loggedUserId);

                    List<new_garaz> list;

                    if (sessionContainer.IsUserAdmin == true)                
                    {
                        var nieruchomosc = svcContext.new_nieruchomoscSet.Where(x => x.new_Wspolnota.Id == sessionContainer.ChosenCommunity.Id).FirstOrDefault();
                        list = svcContext.new_garazSet.Where(x => x.new_new_nieruchomosc_new_garaz.Id == nieruchomosc.Id).ToList().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList();
                    }
                    else
                    {
                        list = svcContext.new_garazSet.Where(x => x.new_Wasciciel1.Id == userIdCrm || x.new_Wasciciel2.Id == userIdCrm || x.new_Walsciciel3.Id == userIdCrm).ToList<new_garaz>();
                    }

                    return list;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }
        
        /// <summary>
        /// Metoda pobierająca wszystkie miejsca parkingowe zalogowanego użytkownika
        /// </summary>
        /// <param name="loggedUserId">Id zalogowanego użytkownika przypisane w CRM</param>
        /// <returns>Lista obiektów new_miejsceparkingowe</returns>
        public IList<new_miejsceparkingowe> Parking(SessionContainer sessionContainer)
        {
            try
            {
                SystemUser systemUser = new SystemUser();
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    var loggedUserId = sessionContainer.UserDetails.useridcrm;               
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    Guid userIdCrm = new Guid(loggedUserId);

                    List<new_miejsceparkingowe> list = new List<new_miejsceparkingowe>();

                    if (sessionContainer.IsUserAdmin == true)
                    {
                        // pobranie nieruchomości budynków wspólnoty
                        var nieruchomosc = svcContext.new_nieruchomoscSet.Where(x => x.new_Wspolnota.Id == sessionContainer.ChosenCommunity.Id).FirstOrDefault();

                        if (nieruchomosc != null)
                        {
                            list.AddRange(svcContext.new_miejsceparkingoweSet.Where(x => x.new_Parking1Id.Id == nieruchomosc.Id).ToList().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList());
                        }                    
                    }
                    else
                    {
                        list = svcContext.new_miejsceparkingoweSet.Where(x => x.new_Wlasciciel.Id == userIdCrm).ToList<new_miejsceparkingowe>();
                    }
                    return list;
                }
            }
            catch (Exception)
            {
                
                throw;
            }
        }
    
    }
}