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

namespace RoyalApps.Controllers
{
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly IReportsRepository _reportsRepository;
        private readonly IHomeRepository _homeRepository;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        private int pageSize = 10;//10

        public ReportsController(IReportsRepository reportsRepository, IHomeRepository homeRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _reportsRepository = reportsRepository;
            _homeRepository = homeRepository;
        }

        #region Zakładka awarie

        /// <summary>
        /// Awarie
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Index()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                UserCheckRepo userCheckRepo = new UserCheckRepo();
                userCheckRepo.SyncName(_homeRepository, sessionContainer);

                var viewModel = new ReportsViewModel(_reportsRepository);
                viewModel.Failures = _reportsRepository.Failures(sessionContainer);

                ViewBag.PageNumber = 0;
                viewModel.IncidentList = new PagedList<Xrm.Incident>(viewModel.Failures, 1, pageSize);
                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Awarie
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Failures(int? page)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                var viewModel = new ReportsViewModel(_reportsRepository);

                viewModel.Failures = _reportsRepository.Failures(sessionContainer);

                int pageNumber = (page ?? 1);
                var lista = viewModel.Failures.ToPagedList(pageNumber, pageSize);

                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                ViewBag.SessionContainer = sessionContainer;

                return View(lista);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Szczegóły awarii
        /// </summary>
        /// <param name="id">id awarii</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult FailureDetails(Guid id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // odczyt szczegółów awarii
                Incident failureDetails = _reportsRepository.FailureDetails(id, sessionContainer);

                // rejestracja odczytu szczegółów awarii w MD
                _reportsRepository.RegistrationShowFailureToMD(sessionContainer, failureDetails);

                var viewModel = new ReportsViewModel(_reportsRepository);
                viewModel.FailureDetails = failureDetails;

                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Drukowanie szczegółów awarii
        /// </summary>
        /// <param name="id">id awarii</param>
        /// <returns></returns>
        [Authorize]
        public void Print(Guid id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // odczyt szczegółów awarii
                Incident failureDetails = _reportsRepository.FailureDetails(id, sessionContainer);

                // rejestracja odczytu szczegółów awarii w MD
                _reportsRepository.RegistrationPrintFailureMD(sessionContainer, failureDetails);

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Nowa awaria - zaczytanie wartości
        /// </summary>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ActionResult FailureAdd()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                var viewModel = new FailuresViewModel();
                viewModel.Failure = new Incident();
                viewModel.Community = sessionContainer.Communities;

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = null;
                ViewBag.error = null;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Failures", "Reports");
            }
        }

        /// <summary>
        /// Nowa awaria - zapisanie danych
        /// </summary>
        /// <param name="model">model awaria</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult FailureAdd(FailuresViewModel model)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                string succes = String.Empty;
                string error = String.Empty;

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                bool result = _reportsRepository.FailureSave(model, sessionContainer);
                if (result)
                {
                    succes = rm.GetString("SuccesText");
                }
                else
                {
                    error = rm.GetString("ErrorText");
                }

                // ustawienie domyślnych wartości
                var viewModel = new FailuresViewModel();
                viewModel.Community = sessionContainer.Communities;
                viewModel.Failure = new Incident();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = succes;
                ViewBag.error = error;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Failures", "Reports");
            }
        }

        /// <summary>
        /// Zaczytanie wartości domyślnych dla wybranej awarri
        /// </summary>
        /// <param name="id">Id awarii</param>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ActionResult FailureEdit(Guid id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                var viewModel = new FailuresViewModel();
                viewModel.Failure = _reportsRepository.FailureDetails(id, sessionContainer);
                viewModel.Community = sessionContainer.Communities;
                viewModel.PriorityStatus = _reportsRepository.RetrieveOptionSet("incident", "prioritycode").Options;
                viewModel.StatusCode = _reportsRepository.RetrieveOptionSet("incident", "statuscode").Options;

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = null;
                ViewBag.error = null;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Failures", "Reports");
            }
        }

        /// <summary>
        /// Edycja awarii - zapisanie danych
        /// </summary>
        /// <param name="model">model awarii</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult FailureEdit(FailuresViewModel model)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                string succes = String.Empty;
                string error = String.Empty;

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                bool result = _reportsRepository.FailureEdit(model, sessionContainer);
                if (result)
                {
                    succes = rm.GetString("SuccesText");
                }
                else
                {
                    error = rm.GetString("ErrorText");
                }

                // ustawienie domyślnych wartości
                var viewModel = new FailuresViewModel();
                viewModel.Community = sessionContainer.Communities;
                viewModel.Failure = new Incident();


                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = succes;
                ViewBag.error = error;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Failures", "Reports");
            }
        }

        /// <summary>
        /// Raport - pobranie danych
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        [HttpGet]
        public ActionResult Report()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                var viewModel = new ReportsViewModel(_reportsRepository);

                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Raport - zapisanie danych
        /// </summary>
        /// <param name="title">tytuł</param>
        /// <param name="description">opis</param>
        /// <returns>View</returns>
        [Authorize]
        [HttpPost, ActionName("Report")]
        public ActionResult Report(string title, string description)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new ReportsViewModel(_reportsRepository);
            var sendReportToMD = _reportsRepository.SendReportToMD(title, description, sessionContainer);

            ViewBag.Sent = sendReportToMD ? "Sprawa została zgłoszona poprawnie" : "Wystąpił błąd. Proszę spróbować ponownie";
            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        #endregion

        #region Zakładka usterki

        /// <summary>
        /// Usterki
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Faults(int? page)
        {
            try
            {
                var viewModel = new ReportsViewModel(_reportsRepository);
                var loggedUserId = User.Identity.GetUserId();

                viewModel.Faults = new List<Xrm.Incident>();

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.Faults.ToPagedList(pageNumber, pageSize);

                return View(lista);
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

        #region Zakładka wnioski

        /// <summary>
        /// Wnioski
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Applies(int? page)
        {
            try
            {
                var viewModel = new ReportsViewModel(_reportsRepository);
                var loggedUserId = User.Identity.GetUserId();

                viewModel.Applies = new List<Xrm.Incident>();

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.Applies.ToPagedList(pageNumber, pageSize);

                return View(lista);
            }
            catch (Exception)
            {

                throw;
            }
        }

        #endregion

    }
}
