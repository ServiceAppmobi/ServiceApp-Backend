using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using RoyalApps.ViewModels.RealEstatesViewModels;
using RoyalApps.Model;
using PagedList;
using RoyalApps.Repositories;
using RoyalApps.Models;
using RoyalApps.Helpers;

namespace RoyalApps.Controllers
{
    [Authorize]
    public class RealEstatesController : Controller
    {
        private readonly IRealEstatesRepository _realEstatesRepository;
        private readonly IHomeRepository _homeRepository;

        private int pageSize = 10;
        public RealEstatesController(IRealEstatesRepository realEstatesRepository, IHomeRepository homeRepository)
        {
            _realEstatesRepository = realEstatesRepository;
            _homeRepository = homeRepository;
        }

        /// <summary>
        /// Nieruchomości
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Index()
        {
            try
            {
                // tworzenie sesji
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                var viewModel = new RealEstatesViewModel(_realEstatesRepository);
            
                UserCheckRepo userCheckRepo = new UserCheckRepo();
                userCheckRepo.SyncName(_homeRepository, sessionContainer);

                ViewBag.SessionContainer = sessionContainer;
                viewModel.Locals = _realEstatesRepository.Locals(sessionContainer);
                ViewBag.PageNumber = 0;
                viewModel.ListLokal = new PagedList<Xrm.new_lokal>(viewModel.Locals, 1, pageSize);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Nieruchomości
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Locals(int? page)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                var viewModel = new RealEstatesViewModel(_realEstatesRepository);
                int pageNumber = (page ?? 1);
            
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                ViewBag.SessionContainer = sessionContainer;
                viewModel.Locals = _realEstatesRepository.Locals(sessionContainer);

                var list = viewModel.Locals.ToPagedList(pageNumber, pageSize);
            
                return View(list);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Piwnice
        /// </summary>
        /// <param name="page">aktualna strona paginacij</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Basements(int? page)
        {
            var viewModel = new RealEstatesViewModel(_realEstatesRepository);

            //Aspnetuserdetails loggedUserDetails = Session["UserDetails"] as Aspnetuserdetails;
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            viewModel.Basements = _realEstatesRepository.Basements(sessionContainer);

            int pageNumber = (page ?? 1);
            var list = viewModel.Basements.ToPagedList(pageNumber, pageSize);
            
            ViewBag.SessionContainer = sessionContainer;
            ViewBag.PageNumber = pageNumber * pageSize - pageSize;
            
            return View(list);
        }

        /// <summary>
        /// Garaże
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Garages(int? page)
        {
            var viewModel = new RealEstatesViewModel(_realEstatesRepository);

            //Aspnetuserdetails loggedUserDetails = Session["UserDetails"] as Aspnetuserdetails;
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            viewModel.Garages = _realEstatesRepository.Garages(sessionContainer);

            int pageNumber = (page ?? 1);
            var lista = viewModel.Garages.ToPagedList(pageNumber, pageSize);

            ViewBag.SessionContainer = sessionContainer;
            ViewBag.PageNumber = pageNumber * pageSize - pageSize;

            return View(lista);
        }

        /// <summary>
        /// Parking
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Parking(int? page)
        {
            var viewModel = new RealEstatesViewModel(_realEstatesRepository);

            //Aspnetuserdetails loggedUserDetails = Session["UserDetails"] as Aspnetuserdetails;
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);            
            viewModel.Parking = _realEstatesRepository.Parking(sessionContainer);
                   
            int pageNumber = (page ?? 1);
            var lista = viewModel.Parking.ToPagedList(pageNumber, pageSize);
            
            ViewBag.PageNumber = pageNumber * pageSize - pageSize;
            ViewBag.SessionContainer = sessionContainer;

            return View(lista);
        }
    }
}
