using RoyalApps.Repostories;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using RoyalApps.ViewModels.ReportsViewModel;
using System.Web.Security;
using Xrm;
using PagedList;
using RoyalApps.Repositories;
using RoyalApps.Models;
using RoyalApps.Helpers;
using System.Reflection;
using System.Resources;
using RoyalApps.ViewModels.ServicesViewModel;

namespace RoyalApps.Controllers
{
    [Authorize]
    public class ServicesController : Controller
    {
        private readonly IServicesRepository _servicesRepository; 
        private readonly IHomeRepository _homeRepository;
        
        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        private int pageSize = 10;//10

        public ServicesController(IServicesRepository servicesRepository, IHomeRepository homeRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _servicesRepository = servicesRepository;
            _homeRepository = homeRepository;
        }

        #region Obsługa prawna

        /// <summary>
        /// Formularz Obsługa Prawna
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        public ActionResult LegalSupport(int? page)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            var viewModel = new ServicesViewModel();

            ViewBag.SessionContainer = sessionContainer;

            return View();
        }

        #endregion

        #region Ubezpieczenia

        /// <summary>
        /// Formularz Insurance
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        public ActionResult Insurance(int? page)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            var viewModel = new ServicesViewModel();

            ViewBag.SessionContainer = sessionContainer;

            return View();
        }

        #endregion
    }
}
