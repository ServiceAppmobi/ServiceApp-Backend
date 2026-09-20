using RoyalApps.Repostories;
using RoyalApps.ViewModels.FinancesViewModels;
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
using Microsoft.Xrm.Sdk.Metadata;
using Xrm;
using System.Resources;
using System.Reflection;
using System.Globalization;

namespace RoyalApps.Controllers
{
    public class FinancesController : Controller
    {
        //Tworzymy sesje
        private UserManager<ApplicationUser> UserManager;

        private readonly IHomeRepository _homeRepository;
        private readonly IFinancesRepository _financesRepository;
        private int pageSize = 10;
        
        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        public FinancesController(IHomeRepository homeRepository, IFinancesRepository financesRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            this._homeRepository = homeRepository;
            this._financesRepository = financesRepository;
        }

        #region Bilans

        /// <summary>
        /// Finances
        /// </summary>
        /// <returns>View</returns>
        public ActionResult Index()
        {
            // sesja
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new FinancesViewModel();
            var userPackageNarrow = Convert.ToDateTime(sessionContainer.UserPackageNarrow);

            viewModel.BalanceChart = _financesRepository.GenerateBalanceDiagram(sessionContainer, userPackageNarrow);
            ViewBag.SessionContainer = sessionContainer;

            return View(viewModel);
        }

        #endregion

        #region Wpłaty

        /// <summary>
        /// Wpłaty wybranej wspólnoty
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Incomes(int? page)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);            
            
            var viewModel = new FinancesViewModel();           
            int pageNumber = (page ?? 1);
            
            ViewBag.PageNumber = pageNumber * pageSize - pageSize;
            ViewBag.SessionContainer = sessionContainer;
            viewModel.Incomes = _financesRepository.GetIncomesByCommunity(sessionContainer).ToPagedList(pageNumber, pageSize);
            viewModel.IncomesChart = _financesRepository.GenerateIncomesDiagram(sessionContainer);      
      
            return View(viewModel);       
        }

        #endregion

        #region Rachunki

        /// <summary>
        /// Rachunki
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <param name="billId">id rachunku</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Bills(int? page, Guid? billId)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            
            var viewModel = new FinancesViewModel();
            int pageNumber = (page ?? 1);
            var message = String.Empty;

            // usuwamy rachunek jeśli istnieje billId
            if (billId != null)
            {
                message = DeleteBill(billId.Value);
            }

            ViewBag.PageNumber = pageNumber * pageSize - pageSize;           
            ViewBag.SessionContainer = sessionContainer;
            ViewBag.message = message;
            viewModel.Bills = _financesRepository.GetBillsByCommunity(sessionContainer).ToPagedList(pageNumber, pageSize);
            viewModel.BillsChart = _financesRepository.GenerateBillsDiagram(sessionContainer);

            return View(viewModel);
        }

        /// <summary>
        /// Dodanie rachunku - zaczytanie danych
        /// </summary>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ViewResult AddBill()
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            ViewBag.SessionContainer = sessionContainer;

            var model = new BillsViewModel();

            model.OptionsRodzajRachunku = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_rodzajrachunku").Options;
            model.OptionsStatus = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_status").Options;
            model.OptionsPrzeznaczenie = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_przeznaczenie").Options;
            model.Issuers = _financesRepository.GetIssuersList();
            model.Bill = new Xrm.new_fakturawprowadzanie();

            return View(model);
        }

        /// <summary>
        /// Dodanie rachunku - zapisanie danych
        /// </summary>
        /// <param name="model">model rachunku</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ViewResult AddBill(BillsViewModel model)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new FinancesViewModel();
            string succes = String.Empty;
            string error = String.Empty;

            if (model.Bill == null || String.IsNullOrEmpty(model.Bill.new_Identyfikatorfakruty) ||
                model.Bill.new_Status == null || model.Bill.new_Status.Value == 0 ||
                model.Bill.new_Przeznaczenie == null || model.Bill.new_Przeznaczenie.Value == 0 ||
                model.Bill.new_Rodzajrachunku == null || model.Bill.new_Rodzajrachunku.Value == 0 ||
                model.Bill.new_Wystawca == null || model.Bill.new_Wystawca.Id == Guid.Empty ||
                model.Bill.new_cznakwota == 0)
            {
                error = rm.GetString("BillErrorTextEmpty");
            }

            if (sessionContainer.ChosenCommunity == null)
            {
                error = rm.GetString("BillErrorNoCommunity");
            }

            var result = _financesRepository.SaveBillToCrm(model, sessionContainer);

            if (result)
            {
                succes = rm.GetString("SuccesText");
            }
            else
            {
                error = rm.GetString("ErrorText");
            }

            ViewBag.SessionContainer = sessionContainer;
            ViewBag.succes = succes;
            ViewBag.error = error;

            BillsViewModel newModel = new BillsViewModel();
            newModel.OptionsRodzajRachunku = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_rodzajrachunku").Options;
            newModel.OptionsStatus = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_status").Options;
            newModel.OptionsPrzeznaczenie = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_przeznaczenie").Options;
            newModel.Issuers = _financesRepository.GetIssuersList();
            newModel.Bill = new Xrm.new_fakturawprowadzanie();

            return View(newModel);
        }

        /// <summary>
        /// Edycja rachunku
        /// </summary>
        /// <param name="billId">id edytowanego rachunku</param>
        /// <returns>View</returns>
        [Authorize]
        public ViewResult EditBill(Guid billId)
        {
            if (billId != Guid.Empty)
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;

                var model = new BillsViewModel();

                model.OptionsRodzajRachunku = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_rodzajrachunku").Options;
                model.OptionsStatus = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_status").Options;
                model.OptionsPrzeznaczenie = _homeRepository.RetrieveOptionSet("new_fakturawprowadzanie", "new_przeznaczenie").Options;
                model.Issuers = _financesRepository.GetIssuersList();
                model.Bill = _financesRepository.GetBillFromCrm(billId);

                if (model.Bill != null)
                {
                    return View(model);
                }
                else
                {
                    return null;
                }
            }
            else
            {
                return null;
            }
        }

        /// <summary>
        /// Usuwanie rachunku
        /// </summary>
        /// <param name="billId">id usuwanego rachunku</param>
        /// <returns>View</returns>
        [Authorize]
        public String DeleteBill(Guid billId)
        {
            var result = _financesRepository.DeleteBillFromCrm(billId);
            var message = String.Empty;

            if (result)
            {
                message = rm.GetString("BillDeleteOk");
            }
            else
            {
                message = rm.GetString("BillDeleteError");
            }

            return message;
        }

        #endregion

        #region Faktury

        /// <summary>
        /// Faktury
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Invoices(int? page)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            var viewModel = new FinancesViewModel();
            int pageNumber = (page ?? 1);

            ViewBag.PageNumber = pageNumber * pageSize - pageSize;
            ViewBag.SessionContainer = sessionContainer;
            viewModel.Invoices = _financesRepository.GetInvoicesByCommunity(sessionContainer).ToPagedList(pageNumber, pageSize);
            viewModel.InvoicesChart = _financesRepository.GenerateInvoicesDiagram(sessionContainer);
            //var x = homeRepository.RetrieveOptionSet("invoice", "statuscodename");
            ViewBag.StatusCodeOptions = _homeRepository.RetrieveOptionSet("invoice", "statecode");
            
            return View(viewModel);
        }

        #endregion

        #region Zaliczki czynszowe

        /// <summary>
        /// Zaliczki czynszowe
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Rent(int? page)
        {
            var viewModel = new FinancesViewModel();
            int pageNumber = (page ?? 1);
            ViewBag.PageNumber = pageNumber * pageSize - pageSize;
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            ViewBag.SessionContainer = sessionContainer;
            viewModel.Rent = _financesRepository.GetRentByCommunity(sessionContainer).ToPagedList(pageNumber, pageSize);
            viewModel.RentChart = _financesRepository.GenerateRentDiagram(sessionContainer);

            return View(viewModel);
        }

        #endregion

        #region Przychód

        /// <summary>
        /// Pobranie przychodu wybranej wspólnoty
        /// </summary>
        /// <param name="page">aktualna strona paginacji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Profits(int? page)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            var viewModel = new FinancesViewModel();
            int pageNumber = (page ?? 1);

            ViewBag.PageNumber = pageNumber * pageSize - pageSize;
            ViewBag.SessionContainer = sessionContainer;
            viewModel.Profits = _financesRepository.GetProfitsByCommunity(sessionContainer).ToPagedList(pageNumber, pageSize);
            viewModel.ProfitsChart = _financesRepository.GenerateProfitsDiagram(sessionContainer);

            return View(viewModel);
        }

        /// <summary>
        /// Dodaj nowy dokument przchód - pobranie danych
        /// </summary>
        /// <returns>View</returns>
        [HttpGet]
        [Authorize]
        public ViewResult ProfitAdd()
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            
            var model = new ProfitViewModel();
            model.OptionsAccountsType = _homeRepository.RetrieveOptionSet("new_przychod", "new_rodzajrachunku").Options;
            model.OptionsStatus = _homeRepository.RetrieveOptionSet("new_przychod", "new_status").Options;
            model.OptionsCause = _homeRepository.RetrieveOptionSet("new_przychod", "new_przyczyna").Options;
            model.Communities = sessionContainer.Communities;
            model.Profit = new Xrm.new_przychod();
            
            ViewBag.SessionContainer = sessionContainer;
            
            return View(model);
        }

        /// <summary>
        /// Dodaj nowy dokument przchód - zapisanie danych
        /// </summary>
        /// <param name="model">Obiekt przychód</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult ProfitAdd(ProfitViewModel model)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                string succes = String.Empty;
                string error = String.Empty;

                // jeśli nie jestem adminem nie mam dostępu do modułu
                if (!sessionContainer.IsUserAdmin) throw new Exception();

                bool result = _financesRepository.SaveProfit(model);
                if (result)
                {
                    succes = rm.GetString("SuccesText");
                }
                else
                {
                    error = rm.GetString("ErrorText");
                }

                // ustawienie domyślnych wartości
                var viewModel = new ProfitViewModel();
                viewModel.OptionsAccountsType = _homeRepository.RetrieveOptionSet("new_przychod", "new_rodzajrachunku").Options;
                viewModel.OptionsStatus = _homeRepository.RetrieveOptionSet("new_przychod", "new_status").Options;
                viewModel.OptionsCause = _homeRepository.RetrieveOptionSet("new_przychod", "new_przyczyna").Options;
                viewModel.Communities = sessionContainer.Communities;
                viewModel.Profit = new new_przychod();

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.succes = succes;
                ViewBag.error = error;

                return View(viewModel);
            }
            catch (Exception)
            {

                return RedirectToAction("Profits", "Finances");
            }
        }

        #endregion
    }
}