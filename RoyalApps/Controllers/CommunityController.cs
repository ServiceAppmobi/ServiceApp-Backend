using RoyalApps.Repostories;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using RoyalApps.ViewModels.CommunityViewModels;
using Xrm;
using System.Net.Http;
using RoyalApps.Helpers;
using PagedList;
using RoyalApps.Repositories;
using RoyalApps.Models;
using System.Resources;
using System.Reflection;

namespace RoyalApps.Controllers
{
    public class CommunityController : Controller
    {
        private readonly ICommunityRepostiory _communityRepository;
        public readonly IHomeRepository _homeRepository;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        public CommunityController(ICommunityRepostiory communityRepository, IHomeRepository homeRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            _communityRepository = communityRepository;
            _homeRepository = homeRepository;
        }

        [Authorize]
        public ActionResult Index()
        {
            // sessja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            UserCheckRepo userCheckRepo = new UserCheckRepo();
            userCheckRepo.SyncName(_homeRepository, sessionContainer);

            var viewModel = new CommunityViewModel(_communityRepository);

            ViewBag.SessionContainer = sessionContainer;
            viewModel.AccountList = _communityRepository.CommunityHousing(sessionContainer);
            viewModel.Aaccountant = _communityRepository.Aaccountant(sessionContainer);

            return View(viewModel);
        }

        /// <summary>
        /// Formularz wspólnota
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Community()
        {
            // sessja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new CommunityViewModel(_communityRepository);
            viewModel.AccountList = _communityRepository.CommunityHousing(sessionContainer);
            viewModel.Aaccountant = _communityRepository.Aaccountant(sessionContainer);
            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        /// <summary>
        /// Formularz Info wspólnoty
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Info()
        {
            // sessja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new CommunityViewModel(_communityRepository);
            viewModel.AccountList = _communityRepository.CommunityHousing(sessionContainer);
            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        /// <summary>
        /// Informacje finansowe
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult FinancialInfo()
        {
            // sessja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new CommunityViewModel(_communityRepository);
            viewModel.AccountList = _communityRepository.CommunityHousing(sessionContainer);
            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        /// <summary>
        /// Członkowie wspólnoty
        /// </summary>
        /// <param name="page">strona</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Members(int? page)
        {
            // sesja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            int pageSize = 10;
            int pageNumber = (page ?? 1);

            var viewModel = new CommunityViewModel(_communityRepository);
            viewModel.AccountList = _communityRepository.CommunityHousing(sessionContainer);
            viewModel.ContactList = _communityRepository.CommunityContacts(viewModel.AccountList.ElementAt(0).Id).ToPagedList(pageNumber, pageSize);

            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel.ContactList);
        }

        /// <summary>
        /// Zarząd
        /// </summary>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ActionResult Management()
        {
            // sessja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new CommunityViewModel(_communityRepository);
            viewModel.AccountList = _communityRepository.CommunityHousing(sessionContainer);
            viewModel.MembersOfABoard = _communityRepository.MembersOfABoard(sessionContainer);

            // domyslne ustawienie checkboxów       
            viewModel.Acount = _homeRepository.GetCommunitiesByUser(sessionContainer.UserDetails.userid.ToString()).FirstOrDefault();

            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        /// <summary>
        /// Zarząd
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult Management(HttpRequestMessage req)
        {
            // sessja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            // jeśli był zapis udostępnienia danych
            if (Request.Form["change"] == "true")
            {
                // obsługa zapisu widoczności pól
                int udostpninazwiska = 0;
                int udostpnitelefon = 0;
                int udostpniEmail = 0;

                if (String.IsNullOrEmpty(Request.Form["new_Udostpninazwiska"]))
                    udostpninazwiska = 0;
                else
                    udostpninazwiska = 1;

                if (String.IsNullOrEmpty(Request.Form["new_Udostpnitelefon"]))
                    udostpnitelefon = 0;
                else
                    udostpnitelefon = 1;

                if (String.IsNullOrEmpty(Request.Form["new_UdostpniEmail"]))
                    udostpniEmail = 0;
                else
                    udostpniEmail = 1;

                // zapis wartości w bazie
                int[] checkbox = { udostpninazwiska, udostpnitelefon, udostpniEmail };
                var result = _communityRepository.AccountShareUpdate(checkbox, sessionContainer);
            }

            var viewModel = new CommunityViewModel(_communityRepository);
            viewModel.AccountList = _communityRepository.CommunityHousing(sessionContainer);
            viewModel.MembersOfABoard = _communityRepository.MembersOfABoard(sessionContainer);

            // domyslne ustawienie checkboxów       
            viewModel.Acount = _homeRepository.GetCommunitiesByUser(sessionContainer.UserDetails.userid.ToString()).FirstOrDefault();

            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        /// <summary>
        /// Dodanie potencjalnego kleinta do tabeli Lead
        /// </summary>
        /// <param name="postForm">tablica post</param>
        /// <returns>View</returns>
        [HttpPost]
        //[Authorize]
        public ActionResult AddNew(LeadFormModel postForm)
        {
            try
            {
                var viewModel = new CommunityViewModel(_communityRepository);

                // sprawdzamy i walidujemy czy dane jakie przyszły z formulazra są pełne i możemy dodac nowe konto
                ValidateAccountForm validateAccountForm = new ValidateAccountForm(postForm);

                // jeśli walidacja przeszła tworzymy obiekt i dodajemy do CRMa
                Lead lead = new Lead()
                {
                    FirstName = postForm.name,
                    LastName = postForm.surname,
                    Telephone1 = postForm.phone_1,
                    MobilePhone = postForm.phone_2,
                    EMailAddress1 = postForm.email,
                    Address1_Line1 = postForm.street,
                    Address1_Line2 = postForm.number,
                    Address1_City = postForm.city,
                    Address1_Country = postForm.region,
                    Address2_Country = postForm.country,
                    new_Terminplanowanegowdroeniarozwizania = postForm.question_1,
                    new_Wielkowsplnoty = postForm.question_2,
                    new_Jakicelmabyosignity = postForm.question_3,
                    new_Kiedysikontaktowawtejsprawie = postForm.question_4,
                    Description = postForm.question_5
                };

                // dodajemy nowego leada jeśli ok wysyłamy maila
                bool result = _communityRepository.AddNewLead(lead);
                if (result)
                {
                    // wysłanie maila do klienta oraz administratora
                    EmailHelper.SendWelcomeEmail(lead, "serviceapp@propertiesplatform.com", rm);
                    ViewBag.Information = "Potencjalny klient zarejestrowany pomyślnie.";
                }
                else
                {
                    ViewBag.Information = "Błąd podczas rejestracji proszę spróbować ponownie.";
                }

                return View(viewModel);
            }
            catch (Exception)
            {

                throw;
            }
        }

    }
}
