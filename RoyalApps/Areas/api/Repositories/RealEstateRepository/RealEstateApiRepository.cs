using NHibernate;
using NHibernate.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NHibernate.Criterion;
using RoyalApps.Helpers;
using System.Resources;

namespace RoyalApps.Areas.API.Repostories
{
    using Newtonsoft.Json;
    using System.Drawing;
    using System.Web;
    using RoyalApps.Areas.API.Repostories;
    using Xrm;
    using Microsoft.Xrm.Client;
    using Microsoft.Xrm.Client.Services;
    using Microsoft.AspNet.Identity;
    using RoyalApps.Controllers;
    using Microsoft.AspNet.Identity.EntityFramework;
    using RoyalApps.Model;
    using RoyalApps.Models;
    using Microsoft.Xrm.Sdk.Query;
    using RoyalApps.Helpers;
    using DotNet.Highcharts;
    using DotNet.Highcharts.Options;
    using DotNet.Highcharts.Enums;
    using Microsoft.Xrm.Sdk.Metadata;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using System.Reflection;
    using RoyalApps.Data.SqlServer.Mapping;
    using RoyalApps.Data.ModelMaps;
    using Ninject.Activation;
    using System.IO;
    using RoyalApps.Areas.API.Models;
    using RoyalApps.ViewModels.HomeViewModels;
    using NHibernate.Util;
    using RoyalApps.Areas.api.Repositories;
    using Microsoft.Xrm.Tooling.Connector;

    public class RealEstateApiRepository : BaseRepository, IRealEstateApiRepository
    {
        //Tworzymy sesje
        private readonly ISession _session;
        private UserManager<ApplicationUser> UserManager;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        //Inicjalizacja repozytorium
        public RealEstateApiRepository(ISession session)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
                UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
            }
            _session = session;
        }


        /// <summary>
        /// Mieszkanai użytkownika
        /// </summary>
        /// <param name="userCrmId">ID użytkownika w CRM</param>
        /// <param name="IsUserAdmin">Czy jest adminem</param>
        /// <returns>Lista obiektów new_lokal</returns>
        public IList<new_lokal> GetLocals(Guid userCrmId, bool IsUserAdmin)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    IList<new_lokal> localList;

                    if (IsUserAdmin == true)
                    {
                        localList = svcContext.new_lokalSet.Where(x => x.new_account_new_lokal_Wsplnota.AccountId == userCrmId).ToList<new_lokal>().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList();
                    }
                    else
                    {
                        localList = svcContext.new_lokalSet.Where(x => x.new_wasciciel.Id == userCrmId || x.new_Wlasciciel.Id == userCrmId || x.new_wlasciciel2.Id == userCrmId || x.new_wasciciel3.Id == userCrmId || x.new_Najemca1.Id == userCrmId).ToList<new_lokal>();
                    }

                    return localList;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Piwnice użytkowników
        /// </summary>
        /// <param name="userCrmId">ID użytkownika w CRM</param>
        /// <param name="IsUserAdmin">Czy jest adminem</param>
        /// <param name="communityId">ID wspólnoty</param>
        /// <returns>Lista obiektów new_piwnica</returns>
        public IList<new_piwnica> GetBasements(Guid userCrmId, bool IsUserAdmin, Guid communityId)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // piwnice
                    List<new_piwnica> basementList = new List<new_piwnica>();

                    if (IsUserAdmin == true)
                    {
                        // pobranie listy budynków
                        svcContext.new_budynekSet.Where(x => x.new_account_new_budynek_Wsplnota.AccountId == communityId).ForEach(y =>
                        {
                            if (y != null)
                            {
                                // dodanie piwnic każdego budynku do listy
                                basementList.AddRange(svcContext.new_piwnicaSet.Where(x => x.new_Budynek.Id == y.Id).ToList().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList());
                            }
                        });
                    }
                    else
                    {
                        basementList = svcContext.new_piwnicaSet.Where(x => x.new_Wlasciciel1.Id == userCrmId || x.new_wlasciciel2.Id == userCrmId || x.new_Wlasciciel3.Id == userCrmId || x.new_Najemca.Id == userCrmId).ToList<new_piwnica>();
                    }

                    return basementList;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Garaże użytkowników
        /// </summary>
        /// <param name="userCrmId">ID użytkownika w CRM</param>
        /// <param name="IsUserAdmin">Czy jest adminem</param>
        /// <param name="communityId">ID wspólnoty</param>
        /// <returns>Lista obiektów new_garaz</returns>
        public IList<new_garaz> GetGarages(Guid userCrmId, bool IsUserAdmin, Guid communityId)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);
                    List<new_garaz> garageList;

                    if (IsUserAdmin == true)
                    {
                        var nieruchomosc = svcContext.new_nieruchomoscSet.Where(x => x.new_Wspolnota.Id == communityId).FirstOrDefault();
                        garageList = svcContext.new_garazSet.Where(x => x.new_new_nieruchomosc_new_garaz.Id == nieruchomosc.Id).ToList().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList();
                    }
                    else
                    {
                        garageList = svcContext.new_garazSet.Where(x => x.new_Wasciciel1.Id == userCrmId || x.new_Wasciciel2.Id == userCrmId || x.new_Walsciciel3.Id == userCrmId).ToList<new_garaz>();
                    }

                    return garageList;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Parkingi użytkowników
        /// </summary>
        /// <param name="userCrmId">ID użytkownika w CRM</param>
        /// <param name="IsUserAdmin">Czy jest adminem</param>
        /// <param name="communityId">ID wspólnoty</param>
        /// <returns>Lista obiektów new_miejsceparkingowe</returns>
        public IList<new_miejsceparkingowe> GetParkings(Guid userCrmId, bool IsUserAdmin, Guid communityId)
        {
            try
            {
                CrmServiceClient connection = Connection;
                using (OrganizationService proxy = new OrganizationService(connection))
                {
                    XrmServiceContext svcContext = new XrmServiceContext(proxy);

                    // lista parkingów
                    List<new_miejsceparkingowe> parkingList = new List<new_miejsceparkingowe>();

                    if (IsUserAdmin == true)
                    {
                        // pobranie nieruchomości budynków wspólnoty
                        var realEstate = svcContext.new_nieruchomoscSet.Where(x => x.new_Wspolnota.Id == communityId).FirstOrDefault();

                        if (realEstate != null)
                        {
                            parkingList.AddRange(svcContext.new_miejsceparkingoweSet.Where(x => x.new_Parking1Id.Id == realEstate.Id).ToList().OrderBy(x => x.new_name.Length).ThenBy(x => x.new_name).ToList());
                        }
                    }
                    else
                    {
                        parkingList = svcContext.new_miejsceparkingoweSet.Where(x => x.new_Wlasciciel.Id == userCrmId).ToList<new_miejsceparkingowe>();
                    }

                    return parkingList;
                }
            }
            catch (Exception)
            {

                throw;
            }
        }
    }
}