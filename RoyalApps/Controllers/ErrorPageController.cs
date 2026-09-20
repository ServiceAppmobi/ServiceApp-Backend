using RoyalApps.Repostories;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using RoyalApps.ViewModels.ReportsViewModel;
using System.Web.Security;
using PagedList;
using RoyalApps.Repositories;
using RoyalApps.Models;
using RoyalApps.Helpers;

namespace RoyalApps.Controllers
{
    public class ErrorPageController : Controller
    {
        private readonly IHomeRepository _homeRepository;

        public ErrorPageController(IHomeRepository homeRepository)
        {
            _homeRepository = homeRepository;
        }
        // GET: /ErrorPage/
        public ActionResult Index(string error, int? code)
        {
            // tworzenie sesji
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            
            UserCheckRepo userCheckRepo = new UserCheckRepo();
            userCheckRepo.SyncName(_homeRepository, sessionContainer);

            ViewBag.ErrorMessage = error;
            ViewBag.SessionContainer = sessionContainer;
           
            if (code.HasValue)
            {
                ViewBag.HttpCode = code;
            }
            
            return View();
        }
        public ActionResult AjaxIndex(string error, int? code)
        {
            ViewBag.ErrorMessage = error;
            if (code.HasValue)
            {
                ViewBag.HttpCode = code;
            }
            return View();
        }
	}
}