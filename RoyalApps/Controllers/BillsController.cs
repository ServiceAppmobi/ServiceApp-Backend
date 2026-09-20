using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using RoyalApps.ViewModels.BillsViewModels;
using PagedList;
using RoyalApps.Repositories;
using RoyalApps.Models;
using RoyalApps.Helpers;
using System.Web;
using Xrm;

namespace RoyalApps.Controllers
{
    public class BillsController : Controller
    {
        private readonly IBillsRepository _billsRepository;
        private readonly IHomeRepository _homeRepository;

        private int pageSize = 10;

        public BillsController(IBillsRepository billsRepository, IHomeRepository homeRepository)
        {
            _billsRepository = billsRepository;
            _homeRepository = homeRepository;
        }

        #region Saldo

        /// <summary>
        /// Saldo
        /// </summary>
        /// <param name="actionName">Nazwa akcji</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Index(string actionName)
        {
            try
            {
                // ustawiwamy język panelu na podstawie danych z MD
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            
                ViewBag.ActionName = actionName;

                UserCheckRepo userCheckRepo = new UserCheckRepo();
                userCheckRepo.SyncName(_homeRepository, sessionContainer);

                var viewModel = new BillsViewModel(_billsRepository);
                var userPackageNarrow = Convert.ToDateTime(sessionContainer.UserPackageNarrow);

                ViewBag.SessionContainer = sessionContainer;
                viewModel.UserBalance = _billsRepository.UserBalance(sessionContainer);
                viewModel.UserInstallments = _billsRepository.UserInstallments(sessionContainer, userPackageNarrow);
           
                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Saldo
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Balance()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
           
                var viewModel = new BillsViewModel(_billsRepository);
                var userPackageNarrow = Convert.ToDateTime(sessionContainer.UserPackageNarrow);

                UserCheckRepo userCheckRepo = new UserCheckRepo();
                userCheckRepo.SyncName(_homeRepository, sessionContainer);

                ViewBag.SessionContainer = sessionContainer;                    
                viewModel.UserBalance = _billsRepository.UserBalance(sessionContainer);
                viewModel.UserInstallments = _billsRepository.UserInstallments(sessionContainer, userPackageNarrow);
                viewModel.FirstDiagram = _billsRepository.GenerateBalanceDiagram(sessionContainer, userPackageNarrow);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Pozytywna obsługa płatności Przelewy24
        /// </summary>
        /// <param name="p24_session_id">id sesji</param>
        /// <param name="p24_order_id">id zamówienia</param>
        /// <param name="p24_kwota">kwota</param>
        /// <param name="p24_karta">karta</param>
        /// <param name="p24_order_id_full"></param>
        /// <param name="p24_crc">klucz</param>
        /// <returns>View</returns>
        [HttpPost]
        [Authorize]
        public ActionResult PaymentOk(string p24_session_id, string p24_order_id, string p24_kwota, string p24_karta, string p24_order_id_full, string p24_crc)
        {
            string ip = Request.UserHostAddress;
            var viewModel = new BillsViewModel(_billsRepository);

            if (CommonHelper.CheckIfIpIsCorrect(ip))
            {
                string loggedUserId = User.Identity.GetUserId();
                if (p24_session_id.Substring(0, 1) != "$")
                {
                    var updateBillStatus = _billsRepository.UpdateBillStatus(p24_session_id);
                }
                else
                {
                    var sessionIdSplit = p24_session_id.Split('$');
                    var updateBillStatusForUser = _billsRepository.UpdateBillStatusForUser(sessionIdSplit[2]);
                }
                ViewBag.Information = "Płatność dokonana poprawnie.";
                var addNewPayment = _billsRepository.AddNewPayment(p24_kwota, loggedUserId, p24_session_id);
            }
            else
            {
                ViewBag.Information = "Błędny adres ip.";
            }

            return View(viewModel);
        }

        /// <summary>
        /// Błędna obsługa płatności Przelewy24
        /// </summary>
        /// <param name="p24_session_id">id sesji</param>
        /// <param name="p24_order_id">id zamówienia</param>
        /// <param name="p24_kwota">kwota</param>
        /// <param name="p24_karta">karta</param>
        /// <param name="p24_order_id_full"></param>
        /// <param name="p24_crc">klucz</param>
        /// <returns></returns>
        [HttpPost]
        [Authorize]
        public ActionResult PaymentError(string p24_session_id, string p24_order_id, string p24_kwota, string p24_error_code, string p24_order_id_full, string p24_crc)
        {
            string ip = Request.UserHostAddress;
            var viewModel = new BillsViewModel(_billsRepository);

            if (CommonHelper.CheckIfIpIsCorrect(ip))
            {
                ViewBag.Information = "Płatność zakończona niepowowdzeniem. Proszę spróbować ponownie. Kod błędu: " + p24_error_code;
            }
            else
            {
                ViewBag.Information = "Błędny adres ip.";
            }

            return View(viewModel);
        }

        #endregion 

        #region Czynsz

        /// <summary>
        /// Czynsz
        /// </summary>
        /// <param name="page">strona</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Rent(int? page)
        {
            try
            {
                // sessja
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                int pageNumber = (page ?? 1);                
                var viewModel = new BillsViewModel(_billsRepository);
                var userPackageNarrow = Convert.ToDateTime(sessionContainer.UserPackageNarrow);

                ViewBag.SessionContainer = sessionContainer;
                ViewBag.PageNumber = pageNumber * pageSize - pageSize;

                viewModel.UserInstallments = _billsRepository.UserInstallments(sessionContainer, userPackageNarrow);
                viewModel.FirstDiagram = _billsRepository.GenerateFirstDiagram(sessionContainer, userPackageNarrow);
                viewModel.MerchantId = _billsRepository.GetCommunityMerchantId(sessionContainer);
                viewModel.RentResultsList = viewModel.UserInstallments.ToPagedList(pageNumber, pageSize);//do pagelist 

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }            
        }

        /// <summary>
        /// Szczegóły rachunku/czynszu
        /// </summary>
        /// <param name="id">id czynszu/rachunku</param>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Details(string id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // szczegóły rachunku/czynszu
                new_czynsz rent = _billsRepository.PaymentDetails(id);

                // rejestracja odczytu rachunku w MD
                _billsRepository.RegistrationShowRentToMD(sessionContainer, rent);

                var viewModel = new BillsViewModel(_billsRepository);
                viewModel.PaymentDetails = rent;

                ViewBag.SessionContainer = sessionContainer;

                return View(viewModel);
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Drukowanie szczegółów rachunku/czynszu
        /// </summary>
        /// <param name="id">id czynszu/rachunku</param>
        /// <returns>View</returns>
        [Authorize]
        public void  Print(string id)
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

                // szczegóły rachunku/czynszu
                new_czynsz rent = _billsRepository.PaymentDetails(id);

                // rejestracja odczytu rachunku w MD
                _billsRepository.RegistrationPrintRentToMD(sessionContainer, rent);

            }
            catch (Exception)
            {

                throw;
            }
        } 

        #endregion 

        #region Usługi

        /// <summary>
        /// Usługi
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Services()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;
                var viewModel = new BillsViewModel(_billsRepository);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion

        #region Energia elektryczna

        /// <summary>
        /// Energia elektryczna
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Electricity()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;
                var viewModel = new BillsViewModel(_billsRepository);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion

        #region Gaz

        /// <summary>
        /// Gaz
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Gas()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;
                var viewModel = new BillsViewModel(_billsRepository);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion

        #region Ogrzewanie

        /// <summary>
        /// Ogrzewanie
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        public ActionResult Heating()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;
                var viewModel = new BillsViewModel(_billsRepository);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }
       
        #endregion

        #region Woda

        /// <summary>
        /// Woda
        /// </summary>
        /// <returns></returns>
        [Authorize]
        public ActionResult Water()
        {
            try
            {
                SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
                ViewBag.SessionContainer = sessionContainer;
                var viewModel = new BillsViewModel(_billsRepository);

                return View(viewModel);
            }
            catch (Exception)
            {
                
                throw;
            }
        }

        #endregion
 
    }
}
