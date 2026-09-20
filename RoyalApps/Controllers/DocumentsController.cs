using RoyalApps.Repostories;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using RoyalApps.ViewModels.DocumentsViewModel;
using Xrm;
using PagedList;
using RoyalApps.Repositories;
using RoyalApps.Models;
using RoyalApps.Helpers;
using iZarzadca.Libs.Extensions;
using System.Resources;
using System.Reflection;

namespace RoyalApps.Controllers
{
    [Authorize]
    public class DocumentsController : Controller
    {
        private readonly IDocumentsRepository _documentsRepository;
        private readonly IHomeRepository _homeRepository;
        private readonly ICommunityRepostiory _communityRepository;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        private int pageSize = 10;//10

        public DocumentsController(IDocumentsRepository documentsRepository, IHomeRepository homeRepository, ICommunityRepostiory communityRepository)
        {

            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _documentsRepository = documentsRepository;
            _homeRepository = homeRepository;
            _communityRepository = communityRepository;
        }

        #region Zakładka ogłoszenia

        /// <summary>
        /// Ogłoszenia
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Index()
        {
            try
            {
                // tworzenie sessji
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                UserCheckRepo userCheckRepo = new UserCheckRepo();
                userCheckRepo.SyncName(_homeRepository, sessionContainer);

                var viewModel = new DocumentsViewModel(_documentsRepository);
                var loggedUserId = User.Identity.GetUserId();

                ViewBag.PageNumber = 0;
                viewModel.Ads = _documentsRepository.Ads(sessionContainer);
                viewModel.DocumentList = new PagedList<Xrm.new_ogoszenia>(viewModel.Ads, 1, pageSize);
                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Ogłoszenia
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Ads(int? page)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                var viewModel = new DocumentsViewModel(_documentsRepository);
                var loggedUserId = User.Identity.GetUserId();
                int pageNumber = (page ?? 1);


                viewModel.Ads = _documentsRepository.Ads(sessionContainer);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                ViewBag.SessionContainer = sessionContainer;

                var lista = viewModel.Ads.ToPagedList(pageNumber, pageSize);

                return View(lista);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Szczegóły dokumentu
        /// </summary>
        /// <param name="id">id dokumentu</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult AdDetails(Guid id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // odczyt szczegółów ogłoszenia
                new_ogoszenia ad = _documentsRepository.AdDetails(id, sessionContainer);

                // rejestracja odczytu ogłoszenia w MD
                _documentsRepository.RegistrationShowAdToMD(sessionContainer, ad);

                var viewModel = new DocumentsViewModel(_documentsRepository);
                viewModel.AdDetails = ad;
                viewModel.AdDetails.new_Treogloszenia2 = StringExtension.RemoveHTMLTags(viewModel.AdDetails.new_Treogloszenia2);

                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Drukowanie szczegółów wiadomości e-mail
        /// </summary>
        /// <param name="id">id czynszu/rachunku</param>
        /// <returns></returns>
        [Authorize]
        public void Print(Guid id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // odczyt szczegółów ogłoszenia
                new_ogoszenia ad = _documentsRepository.AdDetails(id, sessionContainer);

                // rejestracja odczytu ogłoszenia w MD
                _documentsRepository.RegistrationPrintAdMD(sessionContainer, ad);

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Edycja ogłoszenia - zaczytanie wartości
        /// </summary>
        /// <param name="id">id edytowanego ogłoszenia</param>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ActionResult AdEdit(Guid id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                var model = new AddsViewModel();
                model.AdDetails = _documentsRepository.AdDetails(id, sessionContainer);
                model.AdDetails.new_Treogloszenia2 = StringExtension.RemoveHTMLTags(model.AdDetails.new_Treogloszenia2);
                model.Community = _communityRepository.GetCommunity(sessionContainer);

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = null;
                ViewBag.error = null;

                return View(model);
            }
            catch (Exception)
            {

                return RedirectToAction("Ads", "Documents");
            }
        }

        /// <summary>
        /// Edycja ogłoszenia - zapis wartości
        /// </summary>
        /// <param name="model">model ogłoszenie</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult AdEdit(AddsViewModel model)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                string succes = String.Empty;
                string error = String.Empty;

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                bool result = _documentsRepository.AdEdit(model);
                if (result)
                {
                    succes = rm.GetString("SuccesText");
                }
                else
                {
                    error = rm.GetString("ErrorText");
                }

                // ustawienie domyślnych wartości
                var viewModel = new AddsViewModel();
                viewModel.Community = _communityRepository.GetCommunity(sessionContainer);
                viewModel.AdDetails = new new_ogoszenia();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = succes;
                ViewBag.error = error;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Ads", "Documents");
            }
        }

        /// <summary>
        /// Dodanie ogłoszenia - zaczytanie danych
        /// </summary>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ActionResult AdAdd()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                var viewModel = new AddsViewModel();
                viewModel.Community = sessionContainer.Communities;
                viewModel.AdDetails = new new_ogoszenia();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = null;
                ViewBag.error = null;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Ads", "Documents");
            }
        }

        /// <summary>
        /// Dodanie ogłoszenia - zapisanie danych
        /// </summary>
        /// <param name="model">Model ogłoszenie</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult AdAdd(AddsViewModel model)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                string succes = String.Empty;
                string error = String.Empty;

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                bool result = _documentsRepository.AdSave(model);
                if (result)
                {
                    succes = rm.GetString("SuccesText");
                }
                else
                {
                    error = rm.GetString("ErrorText");
                }

                // ustawienie domyślnych wartości
                var viewModel = new AddsViewModel();
                viewModel.Community = _communityRepository.GetCommunity(sessionContainer);
                viewModel.AdDetails = new new_ogoszenia();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = succes;
                ViewBag.error = error;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Ads", "Documents");
            }
        }

        #endregion

        #region Zakładka głosowanie

        /// <summary>
        /// Formatka Głosowanie
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Votings(int? page)
        {
            try
            {
                var viewModel = new DocumentsViewModel(_documentsRepository);
                var loggedUserId = User.Identity.GetUserId();

                viewModel.Votings = new List<Xrm.new_ogoszenia>();

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.Votings.ToPagedList(pageNumber, pageSize);

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;

                return View(lista);
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

        #region Zakładka zaświadczenia

        /// <summary>
        /// Formatka zaświadczenia
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Certificates(int? page)
        {
            try
            {
                var viewModel = new DocumentsViewModel(_documentsRepository);
                var loggedUserId = User.Identity.GetUserId();

                viewModel.Certificates = new List<Xrm.new_ogoszenia>();

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.Certificates.ToPagedList(pageNumber, pageSize);

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;

                return View(lista);
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

        #region Zakładka akty prawne

        /// <summary>
        /// Formatka Akty Prawne
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Acts(int? page)
        {
            try
            {
                var viewModel = new DocumentsViewModel(_documentsRepository);
                var loggedUserId = User.Identity.GetUserId();

                viewModel.Acts = new List<Xrm.new_ogoszenia>();

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.Acts.ToPagedList(pageNumber, pageSize);

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;

                return View(lista);
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

        #region Zakładka sprawozdanie roczne i miesięczne

        /// <summary>
        /// Formularz Sprawozdanie Roczne
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult AnnualReport(int? page)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                var viewModel = new DocumentsViewModel(_documentsRepository);

                ViewBag.SessionContainer = sessionContainer;

                return View();
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Formularz Raport Miesieczny 
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult MonthlyReport(int? page)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                var viewModel = new DocumentsViewModel(_documentsRepository);

                ViewBag.SessionContainer = sessionContainer;

                return View();
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion 
    }
}
