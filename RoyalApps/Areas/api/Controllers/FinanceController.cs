using Newtonsoft.Json;
using RoyalApps.Areas.API.Models;
using RoyalApps.Model;
using RoyalApps.Areas.API.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Web.Http;
using Xrm;
using RoyalApps.Helpers;
using RoyalApps.Repostories;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.api.Filters;
using Swashbuckle.Swagger.Annotations;
using System.Net;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// Fiance controller
    /// </summary>
    public class FinanceController : ApiControllerBase
    {
        private readonly IHomeApiRepository homeApiRepository;
        private readonly IFinanceApiRepository financeApiRepository;
        private readonly ICommunityApiRepository communityApiRepository;

        /// <summary>
        /// Parameterized constructor for DI
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="financeApiRepository"></param>
        /// <param name="communityApiRepository"></param>
        public FinanceController( IHomeApiRepository homeApiRepository, IHomeRepository homeRepository,
            IFinanceApiRepository financeApiRepository, ICommunityApiRepository communityApiRepository) : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.financeApiRepository = financeApiRepository;
            this.communityApiRepository = communityApiRepository; 
        }

        #region Rachunki

        /// <summary>
        /// Get user rent balance
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(RentBalance))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetRentBalance()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);

            //TODO - ustalić czy blokujemy wyswietlanie jak pakiet dla spódzielni wygaśnie
            // pobranie dostępnego pakietu dla konta
            //var userPackageNarrow = GetUserPackageNarrow(userDetail, false);

            if (!communityApiRepository.CheckIfCommunityMember(new Guid(userDetail.useridcrm)))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var balance = financeApiRepository.GetRentBalance(new Guid(userDetail.useridcrm));
            IList<new_czynsz> installmentList = financeApiRepository.GetRents(new Guid(userDetail.useridcrm));
            var instalment = installmentList.OrderBy(x => x.CreatedOn).LastOrDefault();

            var currency = System.Configuration.ConfigurationManager.AppSettings["Currency"];
            var result = new RentBalance()
            {
                Balance = string.Format("{0:N2} {1}", balance, currency),
                LastRent = instalment !=null?
                new RentHeader
                {
                    CreateDate = instalment.CreatedOn,
                    Amount = string.Format("{0:N2} {1}", instalment.new_Kwotarachunku, currency),
                    PaymentDate = instalment.new_Datauregulowanianaleznosci
                } : null
            };

            return Ok(result);
        }

        /// <summary>
        /// Get user rent list
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<RentModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetRents()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);

            //TODO - ustalić czy blokujemy wyswietlanie jak pakiet dla spódzielni wygaśnie
            // pobranie dostępnego pakietu dla konta
            //var userPackageNarrow = GetUserPackageNarrow(userDetail, false);

            if (!communityApiRepository.CheckIfCommunityMember(new Guid(userDetail.useridcrm)))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var rents = financeApiRepository.GetRents(new Guid(userDetail.useridcrm));

            List<RentModel> rentList = new List<RentModel>();

            foreach(var installment in rents)
            {
                RentModel rentModel = new RentModel()
                {
                    amount = installment.new_Kwotarachunku,
                    createDate = installment.CreatedOn,
                    status = installment.new_Statusrachunku != null ? installment.FormattedValues["new_statusrachunku"] : null,
                    paymentDays = MapHelper.GetRentPaymentDays(installment.new_Terminplatnoci.Value)
                };
                rentList.Add(rentModel);
            }

            return Ok(rentList);                
        }


        /// <summary>
        /// Get user paid rent list
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<RentPaidModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetPaidRents()
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);

            //TODO - ustalić czy blokujemy wyswietlanie jak pakiet dla spódzielni wygaśnie
            // pobranie dostępnego pakietu dla konta
            //var userPackageNarrow = GetUserPackageNarrow(userDetail, false);

            if (!communityApiRepository.CheckIfCommunityMember(new Guid(userDetail.useridcrm)))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var rents = financeApiRepository.GetPaidRents(new Guid(userDetail.useridcrm));

            List<RentPaidModel> rentList = new List<RentPaidModel>();

            foreach (var installment in rents)
            {
                RentPaidModel rentModel = new RentPaidModel()
                {
                    amount = installment.new_Kwotawplaty,
                    createDate = installment.CreatedOn,
                    name = installment.new_Nazwisko != null ? installment.new_Nazwisko.Name : string.Empty,
                    local = installment.new_Lokal != null ? installment.new_Lokal.Name : string.Empty,
                    paymentType = installment.new_Typlplatnosci != null ? MapHelper.GetPaymentType(installment.new_Typlplatnosci.Value) : string.Empty
                };
                rentList.Add(rentModel);
            }

            return Ok(rentList);
        }

        /// <summary>
        /// Wpłaty
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>FinanceResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetIncomes(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // pobranie dostępnego pakietu dla konta
                    var userPackageNarrow = GetUserPackageNarrow(userDetail, listParamter.switchAdmin);

                    // pobieramy raty
                    listParamter = listParamter != null ? listParamter : new ListParameterModel();
                    IList<new_wplatyzaliczkiczynszowej> installmentList = financeApiRepository.GetIncomes(listParamter.selectedCommunityId, userPackageNarrow);

                    // lista czynszów
                    List<IncomeModel> incomeList = new List<IncomeModel>();

                    foreach (var installment in installmentList)
                    {
                        IncomeModel incomeModel = new IncomeModel()
                        {
                            date = installment.CreatedOn != null ? installment.CreatedOn.Value : DateTime.Now,
                            name = installment.new_Nazwisko != null ? installment.new_Nazwisko.Name : string.Empty,
                            local = installment.new_Lokal != null ?installment.new_Lokal.Name : string.Empty,
                            amount = installment.new_Kwotawplaty != null ? installment.new_Kwotawplaty : 0,
                            paymentType = installment.new_Typlplatnosci != null ? MapHelper.GetPaymentType(installment.new_Typlplatnosci.Value) : string.Empty,
                            recipient = installment.new_Odbiorca != null ? installment.new_Odbiorca.Name : string.Empty,
                            owner = installment.OwnerId != null ? installment.OwnerId.Name : string.Empty
                        };
                        incomeList.Add(incomeModel);
                    }

                    FinanceResponseMessage<string, IncomeModel> model = new FinanceResponseMessage<string, IncomeModel>()
                    {
                        status = "OK",
                        data = incomeList
                    };

                    // przygotowanie response
                    return JsonHelper<FinanceResponseMessage<string, IncomeModel>>.CreateResponse(model);
                }

                return null;

            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E061, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }

        }

        /// <summary>
        /// Rachunki
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>FinanceResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetBills(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // pobranie dostępnego pakietu dla konta
                    var userPackageNarrow = GetUserPackageNarrow(userDetail, listParamter.switchAdmin);

                    // pobieramy raty
                    IList<new_fakturawprowadzanie> bills = financeApiRepository.GetBills(listParamter.selectedCommunityId, userPackageNarrow);

                    // lista rachunków
                    List<BillModel> billList = new List<BillModel>();
                    var defaultDate = new DateTime();

                    foreach (var bill in bills)
                    {
                        BillModel billModel = new BillModel()
                        {
                            date = bill.CreatedOn != null ? bill.CreatedOn.Value : defaultDate,
                            name = bill.new_Rodzajrachunku != null ? MapHelper.GetAccountType(bill.new_Rodzajrachunku.Value) : string.Empty,
                            invoiceId = bill.new_Identyfikatorfakruty,
                            status = bill.new_Status != null ? MapHelper.GetStatusPay(bill.new_Status.Value) : string.Empty,
                            exhibitor = bill.new_Wystawca != null ? bill.new_Wystawca.Name : string.Empty,
                            amount = bill.new_cznakwota
                        };
                        billList.Add(billModel);
                    }

                    FinanceResponseMessage<string, BillModel> model = new FinanceResponseMessage<string, BillModel>()
                    {
                        status = "OK",
                        data = billList
                    };

                    // przygotowanie response
                    return JsonHelper<FinanceResponseMessage<string, BillModel>>.CreateResponse(model);
                }

                return null;

            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E062, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }

        }

        /// <summary>
        /// Faktury IZarzadca
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>FinanceResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetInvoices(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // pobranie dostępnego pakietu dla konta
                    var userPackageNarrow = GetUserPackageNarrow(userDetail, listParamter.switchAdmin);

                    // pobieramy faktury
                    IList<Invoice> invoices = financeApiRepository.GetInvoices(listParamter.selectedCommunityId, userPackageNarrow);

                    // lista czynszów
                    List<InvoiceModel> invoiceList = new List<InvoiceModel>();
                    var defaultDate = new DateTime();

                    // pobranie wszystkich opcji
                    var statusCodeOptions = HomeRepository.RetrieveOptionSet("invoice", "statecode");

                    foreach (var invoice in invoices)
                    {
                        // pobranie opcji - status
                        var option = statusCodeOptions.Options.ToList().FirstOrDefault(x => x.Label.LocalizedLabels[1].Label == invoice.StateCode.Value.ToString());

                        InvoiceModel invoiceModel = new InvoiceModel()
                        {
                            date = invoice.CreatedOn != null ? invoice.CreatedOn.Value : defaultDate,
                            type = invoice.new_Rodzajrachunku != null ? MapHelper.GetAccountType(invoice.new_Rodzajrachunku.Value) : string.Empty,
                            invoiceId = invoice.InvoiceNumber,
                            status = option != null ? option.Label.LocalizedLabels[0].Label : string.Empty,
                            client = invoice.CustomerId != null ? invoice.CustomerId.Name : string.Empty,
                            amount = invoice.TotalAmount != null ? invoice.TotalAmount.Value : 0
                        };
                        invoiceList.Add(invoiceModel);
                    }

                    FinanceResponseMessage<string, InvoiceModel> model = new FinanceResponseMessage<string, InvoiceModel>()
                    {
                        status = "OK",
                        data = invoiceList
                    };

                    // przygotowanie response
                    return JsonHelper<FinanceResponseMessage<string, InvoiceModel>>.CreateResponse(model);
                }

                return null;

            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E063, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }

        }

        /// <summary>
        /// Przychód
        /// </summary>
        /// <param name="req">request</param>
        /// <returns>FinanceResponseMessage</returns>
        [HttpPost]
        public HttpResponseMessage GetProfits(HttpRequestMessage req)
        {
            try
            {
                // walidujemy Token
                AuthorizationUser authUser = TokenIsValid(Request);

                if (authUser.userStatus == "OK")
                {
                    // pobieramy parametry z requesta
                    var resultReq = req.Content.ReadAsStringAsync().Result;
                    ListParameterModel listParamter = JsonConvert.DeserializeObject<ListParameterModel>(resultReq);

                    Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(authUser.userId);

                    // pobranie dostępnego pakietu dla konta
                    var userPackageNarrow = GetUserPackageNarrow(userDetail, listParamter.switchAdmin);

                    // pobieramy przychód
                    IList<new_przychod> profits = financeApiRepository.GetProfits(listParamter.selectedCommunityId, userPackageNarrow);

                    // lista czynszów
                    List<ProfitModel> profitList = new List<ProfitModel>();
                    var defaultDate = new DateTime();

                    // pobranie wszystkich opcji
                    var accountCodeOptions = HomeRepository.RetrieveOptionSet("new_przychod", "new_rodzajrachunku");
                    var statusCodeOptions = homeApiRepository.RetrieveOptionSet("new_przychod", "new_status");

                    foreach (var profit in profits)
                    {
                        // pobranie opcji rodzaj rachunku
                        var account = accountCodeOptions.Options.ToList().Where(x => x.Value == profit.new_Rodzajrachunku.Value).Select(x => x.Label.LocalizedLabels[0].Label).FirstOrDefault();
                        // pobranie opcji status rachunku
                        var status = statusCodeOptions.Options.ToList().Where(x => x.Value == profit.new_Status.Value).Select(x => x.Label.LocalizedLabels[0].Label).FirstOrDefault();

                        ProfitModel profitModel = new ProfitModel()
                        {
                            date = profit.CreatedOn != null ? profit.CreatedOn.Value : defaultDate,
                            name = profit.new_name,
                            amount = profit.new_lacznakwota != null ? profit.new_lacznakwota.Value : 0,
                            type = account != null ? account : string.Empty,
                            status = status != null ? status : string.Empty,
                            exhibitor = profit.new_Wystawcarachunku != null ? profit.new_Wystawcarachunku.Name : string.Empty,
                            owner = profit.OwnerId != null ? profit.OwnerId.Name : string.Empty
                        };
                        profitList.Add(profitModel);
                    }

                    FinanceResponseMessage<string, ProfitModel> model = new FinanceResponseMessage<string, ProfitModel>()
                    {
                        status = "OK",
                        data = profitList
                    };

                    // przygotowanie response
                    return JsonHelper<FinanceResponseMessage<string, ProfitModel>>.CreateResponse(model);
                }

                return null;

            }
            catch (Exception Ex)
            {
                var model = ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E064, Ex.InnerException.ToString(), string.Empty);
                return JsonHelper<ResponseModel>.CreateResponse(model);
            }

        }
        
        #endregion

      

    }
}