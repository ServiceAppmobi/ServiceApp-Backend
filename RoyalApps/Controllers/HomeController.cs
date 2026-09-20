using RoyalApps.Repostories;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using PagedList;
using RoyalApps.Models;
using RoyalApps.Model;
using System.Data.SqlClient;
using System.Configuration;
using RoyalApps.Repositories;
using RoyalApps.Helpers;
using System.Threading.Tasks;
using System.Web;
using System.Resources;
using System.Reflection;
using Xrm;
using RoyalApps.Data.ModelMaps;
using DayPilot.Web.Mvc;
using DayPilot.Web.Mvc.Events.Calendar;
using DayPilot.Web.Mvc.Enums;
using DayPilot.Web.Mvc.Json;
using DayPilot.Web.Ui.Events;
using System.IO;
using Newtonsoft.Json;
using System.Web.Script.Serialization;
using System.Collections;
using System.Net;
using Ninject.Activation;

namespace RoyalApps.Controllers
{
    public class HomeController : Controller
    {
        private readonly IHomeRepository _homeRepository;
        private readonly IBillsRepository _billsRepository;
        private readonly IFinancesRepository _financesRepository;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        private int pageSize = 10;

        public HomeController(IHomeRepository homeRepository, IBillsRepository billsRepository, IFinancesRepository financesRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _homeRepository = homeRepository;
            _billsRepository = billsRepository;
            _financesRepository = financesRepository;
        }

        #region Zakładka pierwsze logowanie

        /// <summary>
        /// Pierwsze logowanie do systemu - dashboard
        /// </summary>
        /// <param name="actionName"></param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Index(string actionName)
        {
            try
            {
                // utworzenie danych sesji
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                UserCheckRepo userCheckRepo = new UserCheckRepo();
                userCheckRepo.SyncName(_homeRepository, sessionContainer);

                var viewModel = new HomeViewModel(_homeRepository);

                if (sessionContainer.PanelLanguage == null && sessionContainer.Contact[0].new_Jezyk != null && sessionContainer.Contact[0].new_Jezyk.Value != null)
                {
                    // logowanie do MD
                    HttpRequestBase req = Request;
                    _homeRepository.RegistrationAuthToMD(sessionContainer, req);

                    sessionContainer.PanelLanguage = CommonHelper.TransformLanguageFromIdToCode(sessionContainer.Contact[0].new_Jezyk.Value);
                    var langCookie = new HttpCookie("lang", sessionContainer.PanelLanguage) { HttpOnly = true };
                    Response.AppendCookie(langCookie);

                    return RedirectToAction("Balance", "Bills", new { culture = sessionContainer.PanelLanguage });
                }

                // tłumaczenie nazwy pakietu dla innego języka
                sessionContainer.BasicUserOption = CommonHelper.TransformPackage(sessionContainer.UserPanel, rm);

                // przekazanie do View
                ViewBag.SessionContainer = sessionContainer;
                ViewBag.ActionName = actionName;
                viewModel.CheckBalance = _billsRepository.UserBalance(sessionContainer);
                viewModel.CheckIfChangedPassword = _homeRepository.CheckIfChangedPassword(sessionContainer);
                viewModel.AccountInformations = sessionContainer.Contact;
            
                return View(viewModel);
            }
            catch (Exception e)
            {
                return RedirectToAction("Login", "Account");
            }            
        }

        /// <summary>
        /// Moje dane
        /// </summary>
        /// <param name="email">email</param>
        /// <param name="phone">telefon</param>
        /// <returns>View</returns>
        [Authorize]
        [HttpPost, ActionName("Index")]
        public ActionResult Index(string email, string phone)
        {
            try
            {
                // utworzenie danych sesji
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                var viewModel = new HomeViewModel(_homeRepository);
                var result = _homeRepository.UpdateAccount(sessionContainer.UserDetails.userid, email, phone);

                ViewBag.SessionContainer = sessionContainer;
                viewModel.CheckBalance = _billsRepository.UserBalance(sessionContainer);
                viewModel.CheckIfChangedPassword = _homeRepository.CheckIfChangedPassword(sessionContainer);
                viewModel.AccountInformations = _homeRepository.GetContact(sessionContainer);
            
                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }            
        }

        /// <summary>
        /// Moje dane
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult MyData()
        {
            // utworzenie danych sesji
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new HomeViewModel(_homeRepository);

            ViewBag.SessionContainer = sessionContainer;
            viewModel.AccountInformations = _homeRepository.GetContact(sessionContainer);

            return View(viewModel);
        }

        /// <summary>
        /// Moje dane - zapisanie danych
        /// </summary>
        /// <param name="email">email</param>
        /// <param name="phone">telefon</param>
        /// <returns>View</returns>
        [Authorize]
        [HttpPost]
        public ActionResult MyData(string email, string phone)
        {
            // utworzenie danych sesji
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new HomeViewModel(_homeRepository);
            var result = _homeRepository.UpdateAccount(sessionContainer.UserDetails.userid, email, phone);

            ViewBag.SessionContainer = sessionContainer;
            viewModel.AccountInformations = _homeRepository.GetContact(sessionContainer);

            return View(viewModel);
        }

        /// <summary>
        /// Ustawienie wybranej wspólnoty w sesji
        /// </summary>
        /// <param name="communityId">id wspólnoty</param>
        /// <returns>string</returns>
        [Authorize]
        public ActionResult SetCommunity(string communityId)
        {
            // pobranie Id zalogowanego użytkownika
            var loggedUserId = User.Identity.GetUserId();
            var communityBelongsToUser = _homeRepository.CommunityBelongsToUser(loggedUserId, communityId);

            if (communityBelongsToUser == true)
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                Session.SetChosenCommunity(sessionContainer, _homeRepository, communityId);

                return Json("ok");
            }
            else
            {
                return Json("error");
            }
        }

        /// <summary>
        /// Przełoączenie się z lokatora na adminstratora
        /// </summary>
        /// <returns>string</returns>
        [Authorize]
        public ActionResult SetUserAsAdmin()
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            if (sessionContainer.CanUserBeAdmin == true)
            {
                Session.SetUserAsAdmin(sessionContainer, _homeRepository);
                return RedirectToAction("Index", "Finances");
            }
            else
            {
                return Json("error");
            }
        }

        /// <summary>
        /// Przełączenie sie z administratora na lokatora
        /// </summary>
        /// <returns>Redirect</returns>
        [Authorize]
        public ActionResult SetUserAsTenant()
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            Session.SetUserAsTenant(sessionContainer, _homeRepository);
            
            return RedirectToAction("Index", "Bills");
        }

        /// <summary>
        /// Podsumowanie płatności
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult PaymentSummary()
        {
            var error = Request.QueryString["error"];
            var token = Request.QueryString["token"];
            var errorMessage = Request.QueryString["errorMessage"];

            ViewBag.Status = error == "0" ? rm.GetString("PaymentOk") : rm.GetString("PaymentError");
            
            return View();
        }

        #endregion

        #region Zakładka Infomracje

        /// <summary>
        /// Administrator
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Administrator()
        {
            // utworzenie danych sesji
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            // przekazanie do View
            var viewModel = new HomeViewModel(_homeRepository);
            var loggedUserId = User.Identity.GetUserId();

            ViewBag.SessionContainer = sessionContainer;
            viewModel.Administrator = _homeRepository.GetAdministrator(loggedUserId);

            return View(viewModel);
        }

        /// <summary>
        /// Liczniki
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <param name="selectedLocalId">wybrane id wspólnoty</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Counters(int? page, Guid? selectedLocalId)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                int pageNumber = (page ?? 1);
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;

                var viewModel = new HomeViewModel(_homeRepository);
                var loggedUserId = User.Identity.GetUserId();
                var userPackageNarrow = Convert.ToDateTime(sessionContainer.UserPackageNarrow);
                var counters = _homeRepository.Counters(sessionContainer, loggedUserId, selectedLocalId);
                var countersResults = _homeRepository.CountersResults(counters, userPackageNarrow);

                ViewBag.SelectedLocalId = selectedLocalId;
                ViewBag.SessionContainer = sessionContainer;
                viewModel.CountersResults = countersResults;
                viewModel.Counters = counters;
                viewModel.CounterResultDiagram = _homeRepository.CounterResultDiagram(counters, countersResults);
                viewModel.CounterResultsList = countersResults.ToPagedList(pageNumber, pageSize);

                if (sessionContainer.IsUserAdmin == true)
                {
                    ViewBag.LocalsList = _homeRepository.LocalsForSelectList(_homeRepository.GetLocalsListByChosenCommunity(sessionContainer.ChosenCommunity.AccountId));
                }

                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Szczegóły licznika
        /// </summary>
        /// <param name="id">id licznika</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult CounterDetails(Guid id)
        {
            var viewModel = new HomeViewModel(_homeRepository);

            // odnowienie sesji
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            viewModel.CounterDetails = _homeRepository.CounterDetails(id);
            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        /// <summary>
        /// Dodaj odczyt licznika - pobranie danych
        /// </summary>
        /// <param name="id">id licznika</param>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ActionResult CounterAdd(Guid id)
        {
            try
            {
                var viewModel = new CounterViewModel();

                // odnowienie sesji
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                // sprawdzamy typ licznika
                viewModel.CounterDetails = _homeRepository.CounterDetails(id);
                viewModel.CounterRead = new new_odczytlicznika();

                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Dodanie nowego odczyty licznika - zapis danych
        /// </summary>
        /// <param name="model">model licznika</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult CounterAdd(CounterViewModel model, Guid id)
        {
            try
            {
                // odnowienie sesji
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                var viewModel = new CounterViewModel();
                string succes = String.Empty;
                string error = String.Empty;

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                bool result = _homeRepository.CounterSave(model, sessionContainer, id);
                if (result)
                {
                    succes = rm.GetString("SuccesText");
                }
                else
                {
                    error = rm.GetString("ErrorText");
                }

                // ustawienie domyślnych wartości
                viewModel.CounterDetails = _homeRepository.CounterDetails(id);
                viewModel.CounterRead = new new_odczytlicznika();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = succes;
                ViewBag.error = error;
            
                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Firmy usługowe
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult ServiceCompanies()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                var viewModel = new HomeViewModel(_homeRepository);

                viewModel.ServiceCompanies = null;            
                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// 
        /// </summary>
        /// <returns>View</returns>
        public ActionResult Synchronization_ac2887135fc7f4d05d22fe47fe0da247()
        {
            try
            {
                var viewModel = new HomeViewModel(_homeRepository);

                var test1 = _homeRepository.SychroCommunities();
                var test2 = _homeRepository.SychroTenant(rm);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Kalendarz
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Calendar()
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            var viewModel = new HomeViewModel(_homeRepository);

            viewModel.Calendar = null;
            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        #endregion

        #region Akcje kalendarza

        /// <summary>
        /// Ustawienei daty do sessji
        /// </summary>
        /// <param name="action">akcja kalendarza</param>
        [Authorize]
        public void SetCalendarDate(string action)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            DateTime dt = Convert.ToDateTime(sessionContainer.CalendardStartDate);

            switch (action)
            {
                case "next":
                    dt = dt.AddDays(+7);
                    sessionContainer.CalendardStartDate = dt;
                    break;
                case "previous":
                    dt = dt.AddDays(-7);
                    sessionContainer.CalendardStartDate = dt;
                    break;
                case "today":
                    dt = DateTime.Now.Date;
                    sessionContainer.CalendardStartDate = dt;
                    break;
                default:
                    break;
            }

            Session.SetSessionContainer(sessionContainer);

        }

        /// <summary>
        /// Powrót do poprzedniej akcji
        /// </summary>
        /// <returns></returns>
        [Authorize]
        public async Task<ActionResult> Backend()
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var events = await _homeRepository.GetEvents(sessionContainer, sessionContainer.CalendardStartDate);
            return new Dpc(events, _homeRepository).CallBack(this);
        }

        /// <summary>
        /// Pokazanie akcji kalendarza
        /// </summary>
        /// <param name="id">pokazania kalendarza aktualnie zalogowanej osoby</param>
        /// <returns></returns>
        [Authorize]
        public async Task<ActionResult> CalendarShow(Guid? id)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            CalendarModel calendar = _homeRepository.GetEvent(sessionContainer, id.Value);

            var viewModel = new HomeViewModel(_homeRepository);

            ViewBag.SessionContainer = sessionContainer;
            ViewBag.EventText = calendar.Text;
            ViewBag.EventStartDate = calendar.Datestart;
            ViewBag.EventEndDate = calendar.Dateend;

            return View(viewModel);
        }

        [Authorize]
        public class Dpc : DayPilotCalendar
        {
            private IList<CalendarModel> _events;
            private IHomeRepository _homeRepository;

            public Dpc(IList<CalendarModel> events, IHomeRepository _homeRepository)
            {
                // TODO: Complete member initialization
                this._events = events;
                this._homeRepository = _homeRepository;
            }

            /// <summary>
            /// Funkcja wywoływana przy inicjalizacji, wykonuje pełny update kalendarza
            /// </summary>
            /// <param name="e">Argumenty inicjalizacyjne</param>
            protected override void OnInit(InitArgs e)
            {
                Update(CallBackUpdateType.Full);
            }

            /// <summary>
            /// Funkcja uruchamiana podczas wywoływania komend dla kalendarza
            /// </summary>
            /// <param name="e">Argumenty komendy</param>
            protected override void OnCommand(CommandArgs e)
            {
                switch (e.Command)
                {
                    case "refresh":
                        Update();
                        break;
                    case "previous":
                        StartDate = StartDate.AddDays(-7);
                        Update(CallBackUpdateType.Full);
                        break;
                    case "next":
                        StartDate = StartDate.AddDays(7);
                        Update(CallBackUpdateType.Full);
                        break;
                    case "today":
                        StartDate = ActualDate.GetActualDate();
                        Update(CallBackUpdateType.Full);
                        break;
                }
            }

            /// <summary>
            /// Funkcja pobiera dane podczas zakończenia edycji wydarzenia
            /// </summary>
            protected override void OnFinish()
            {
                if (UpdateType == CallBackUpdateType.None)
                {
                    return;
                }

                Events = from ev in _events select ev;
                //Events = _events.Where(x => x.Datestart == StartDate && x.Dateend == EndDate).ToList();
                DataIdField = "Guid";
                DataTextField = "Text";
                DataStartField = "Datestart";
                DataEndField = "Dateend";
            }

        }

        #endregion

        /// <summary>
        /// Zmiana języka panelu
        /// </summary>
        /// <param name="lang">aktualny język</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult ChangeCulture(string lang)
        {
            var langCookie = new HttpCookie("lang", lang) { HttpOnly = true };
            Response.AppendCookie(langCookie);

            return RedirectToAction("Index", "Home", new { culture = lang });
        }

    }
}