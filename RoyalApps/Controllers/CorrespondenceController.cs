using RoyalApps.Repostories;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using RoyalApps.ViewModels.CorrespondenceViewModel;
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
    public class CorrespondenceController : Controller
    {
        private readonly ICorrespondenceRepository _correspondenceRepository;
        private readonly IHomeRepository _homeRepository;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        private int pageSize = 10;

        public CorrespondenceController(ICorrespondenceRepository correspondenceRepository, IHomeRepository homeRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _correspondenceRepository = correspondenceRepository;
            _homeRepository = homeRepository;
        }

        #region Email

        /// <summary>
        /// Lista e-maili
        /// </summary>
        /// <returns>View</returns>
        public ActionResult Index()
        {
            try
            {
                // tworzenie sesji
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                UserCheckRepo userCheckRepo = new UserCheckRepo();
                userCheckRepo.SyncName(_homeRepository, sessionContainer);

                var viewModel = new CorrespondenceViewModel(_correspondenceRepository);

                viewModel.CorrespondenceEmail = _correspondenceRepository.CorrespondenceEmail(sessionContainer);
                viewModel.EmailList = new PagedList<Xrm.Email>(viewModel.CorrespondenceEmail, 1, pageSize);

                ViewBag.PageNumber = 0;            
                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Lista e-maili z paginacją
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        public ActionResult Emails(int? page)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                var viewModel = new CorrespondenceViewModel(_correspondenceRepository);
                viewModel.CorrespondenceEmail = _correspondenceRepository.CorrespondenceEmail(sessionContainer);            

                int pageNumber = (page ?? 1);   
                var lista = viewModel.CorrespondenceEmail.ToPagedList(pageNumber, pageSize);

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
        /// Szczegóły wiadomości e-mail
        /// </summary>
        /// <param name="id">Id wiadomości</param>
        /// <returns>View</returns>
        public ActionResult Details(Guid id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // odczyt szczegółów email
                Email email = _correspondenceRepository.CorrespondenceEmailDetails(id, sessionContainer);
                
                // rejestracja odczytu emaila w MD
                _correspondenceRepository.RegistrationShowEMailToMD(sessionContainer, email);

                // usuwamy znaki html
                var viewModel = new CorrespondenceViewModel(_correspondenceRepository);
                viewModel.CorrespondenceEmailDetails = email;
                viewModel.CorrespondenceEmailDetails.Description = StringExtension.RemoveHTMLTags(email.Description);
                    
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

                // odczyt szczegółów email
                Email email = _correspondenceRepository.CorrespondenceEmailDetails(id, sessionContainer);
                
                // rejestracja odczytu rachunku w MD
                _correspondenceRepository.RegistrationPrintEmailMD(sessionContainer, email);

            }
            catch (Exception)
            {

                throw;
            }
        } 

        /// <summary>
        /// Wysyłanie maila z poziomu administratora
        /// </summary>
        /// <returns>View</returns>
        [HttpGet]
        public ActionResult EmailSend()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                var viewModel = new EmailViewModel();
                viewModel.CorrespondenceEmail = new Email();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = null;
                ViewBag.error = null;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Emails", "Correspondence");
            }
        }

        /// <summary>
        /// Wysłanie/zapisanie emaila
        /// </summary>
        /// <param name="model">obiekt email</param>
        /// <returns>View</returns>
        [HttpPost]
        public ActionResult EmailSend(EmailViewModel model)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                string succes = String.Empty;
                string error = String.Empty;

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                bool result = _correspondenceRepository.EmailSand(model, sessionContainer);
                if (result)
                {
                    succes = rm.GetString("SuccesText");
                }
                else
                {
                    error = rm.GetString("ErrorText");
                }

                // ustawienie domyślnych wartości
                var viewModel = new EmailViewModel();
                viewModel.CorrespondenceEmail = new Email();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = succes;
                ViewBag.error = error;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Emails", "Correspondence");
            }
        }

        #endregion

        /// <summary>
        /// SMS
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        public ActionResult Sms(int? page)
        {
            try
            {
                var viewModel = new CorrespondenceViewModel(_correspondenceRepository);
                viewModel.CorrespondenceSms = new List<Email>();

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.CorrespondenceSms.ToPagedList(pageNumber, pageSize);

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;            

                return View(lista);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Korespondencja
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        public ActionResult List(int? page)
        {
            try
            {
                var viewModel = new CorrespondenceViewModel(_correspondenceRepository);

                viewModel.CorrespondenceList = new List<Email>();
                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.CorrespondenceList.ToPagedList(pageNumber, pageSize);

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;
            
                return View(lista);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Informacje
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        public ActionResult Information(int? page)
        {
            try
            {
                var viewModel = new CorrespondenceViewModel(_correspondenceRepository);

                viewModel.CorrespondenceInformation = new List<Email>();

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;
                var lista = viewModel.CorrespondenceInformation.ToPagedList(pageNumber, pageSize);

                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;
            
                return View(lista);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

    }
}
