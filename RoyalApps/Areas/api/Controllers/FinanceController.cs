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

        // The apartment is always derived server-side from the logged
        // user's CRM contact (see FinanceApiRepository.ResolveApartment).
        // No client-supplied apartment/community id is accepted here,
        // so one user cannot read another apartment's finances.
        private bool TryGetFinanceUser(out Guid userCrmId)
        {
            userCrmId = Guid.Empty;
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetail == null || !Guid.TryParse(userDetail.useridcrm, out userCrmId))
                return false;
            return communityApiRepository.CheckIfCommunityMember(userCrmId);
        }

        // Currency of the country the apartment/property is in
        // (resolved from CRM in FinanceApiRepository). The global
        // AppSettings["Currency"] is only a fallback for an
        // unknown/unmapped country.
        private static string Currency(FinancesData finances)
        {
            return finances != null && !string.IsNullOrWhiteSpace(finances.Currency)
                ? finances.Currency
                : System.Configuration.ConfigurationManager.AppSettings["Currency"];
        }

        // Same labels as the web Finances/Rent.cshtml status switch,
        // used when CRM returns no formatted status value.
        private static string AdvanceStatusLabel(Microsoft.Xrm.Sdk.OptionSetValue status)
        {
            if (status == null)
                return null;
            switch (status.Value)
            {
                case 100000000: return "Do zapłaty";
                case 100000001: return "Niezapłacone";
                case 100000002: return "Nadpłata";
                case 100000003: return "Niedopłata";
                case 100000004: return "Zapłacone";
                default: return null;
            }
        }

        private static AdvancePaymentModel MapAdvance(new_czynsz instalment, string currency)
        {
            return new AdvancePaymentModel
            {
                id = instalment.Id.ToString(),
                statusCode = instalment.new_Statusrachunku != null
                    ? (int?)instalment.new_Statusrachunku.Value : null,
                // new_sumalaczna is the advance total (set by AddAdvance,
                // shown as GrandTotal on the web); new_kwotarachunku is
                // the older bill amount used by the previous API.
                amount = instalment.new_Sumalaczna ?? instalment.new_Kwotarachunku,
                currency = currency,
                paymentDate = instalment.new_Datauregulowanianaleznosci,
                issuedDate = instalment.CreatedOn,
                dueDate = null,
                paymentDays = instalment.new_Terminplatnoci != null
                    ? MapHelper.GetRentPaymentDays(instalment.new_Terminplatnoci.Value)
                    : 0,
                status = instalment.new_Statusrachunku != null
                    && instalment.FormattedValues.ContainsKey("new_statusrachunku")
                    ? instalment.FormattedValues["new_statusrachunku"]
                    : AdvanceStatusLabel(instalment.new_Statusrachunku)
            };
        }

        private static string PayerName(new_wplatyzaliczkiczynszowej payment)
        {
            // new_nazwisko is the payer contact (set on payment create);
            // new_kontakt is the linked contact on other records.
            if (payment.new_Nazwisko != null && !string.IsNullOrEmpty(payment.new_Nazwisko.Name))
                return payment.new_Nazwisko.Name;
            if (payment.new_Kontakt != null && !string.IsNullOrEmpty(payment.new_Kontakt.Name))
                return payment.new_Kontakt.Name;
            return string.Empty;
        }

        private static ApartmentPaymentModel MapPayment(new_wplatyzaliczkiczynszowej payment, string currency)
        {
            return new ApartmentPaymentModel
            {
                amount = payment.new_Kwotawplaty,
                currency = currency,
                date = payment.new_Datauregulowania ?? payment.CreatedOn,
                payerName = PayerName(payment),
                paymentType = payment.new_Typlplatnosci != null
                    ? MapHelper.GetPaymentType(payment.new_Typlplatnosci.Value)
                    : string.Empty
            };
        }

        /// <summary>
        /// Mobile Finances: apartment balance and advance payments
        /// (Balance tab) plus all payments for that apartment
        /// (Payments tab), for the logged user's apartment only.
        /// GET api/Finance/GetFinances
        /// </summary>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(FinancesModel))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetFinances()
        {
            Guid userCrmId;
            if (!TryGetFinanceUser(out userCrmId))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var finances = financeApiRepository.GetFinances(userCrmId);
            var currency = Currency(finances);
            var lastAdvance = finances.AdvancePayments.FirstOrDefault();

            var result = new FinancesModel
            {
                apartmentId = finances.Apartment != null ? finances.Apartment.Id.ToString() : null,
                apartmentName = finances.Apartment != null ? finances.Apartment.new_name : null,
                balanceAmount = finances.BalanceAmount,
                currency = currency,
                country = finances.Country,
                countryCode = finances.CountryCode,
                currencySymbol = finances.CurrencySymbol,
                balance = string.Format("{0:N2} {1}", finances.BalanceAmount, currency),
                lastRent = lastAdvance != null ? new RentHeader
                {
                    CreateDate = lastAdvance.CreatedOn,
                    Amount = string.Format("{0:N2} {1}",
                        lastAdvance.new_Sumalaczna ?? lastAdvance.new_Kwotarachunku, currency),
                    PaymentDate = lastAdvance.new_Datauregulowanianaleznosci
                } : null,
                advancePayments = finances.AdvancePayments
                    .Select(x => MapAdvance(x, currency)).ToList(),
                payments = finances.Payments
                    .Select(x => MapPayment(x, currency)).ToList()
            };

            return Ok(result);
        }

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
            Guid userCrmId;
            if (!TryGetFinanceUser(out userCrmId))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var finances = financeApiRepository.GetFinances(userCrmId);
            var instalment = finances.AdvancePayments.FirstOrDefault();
            var currency = Currency(finances);
            var result = new RentBalance()
            {
                Balance = string.Format("{0:N2} {1}", finances.BalanceAmount, currency),
                BalanceAmount = finances.BalanceAmount,
                Currency = currency,
                Country = finances.Country,
                CountryCode = finances.CountryCode,
                CurrencySymbol = finances.CurrencySymbol,
                ApartmentId = finances.Apartment != null ? finances.Apartment.Id.ToString() : null,
                ApartmentName = finances.Apartment != null ? finances.Apartment.new_name : null,
                LastRent = instalment != null ?
                new RentHeader
                {
                    CreateDate = instalment.CreatedOn,
                    Amount = string.Format("{0:N2} {1}",
                        instalment.new_Sumalaczna ?? instalment.new_Kwotarachunku, currency),
                    PaymentDate = instalment.new_Datauregulowanianaleznosci
                } : null
            };

            return Ok(result);
        }

        /// <summary>
        /// Get user rent list (advance payments for the logged
        /// user's apartment)
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<RentModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetRents()
        {
            Guid userCrmId;
            if (!TryGetFinanceUser(out userCrmId))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var finances = financeApiRepository.GetFinances(userCrmId);
            var rents = finances.AdvancePayments;
            var currency = Currency(finances);

            List<RentModel> rentList = new List<RentModel>();

            foreach (var installment in rents)
            {
                var advance = MapAdvance(installment, currency);
                RentModel rentModel = new RentModel()
                {
                    amount = advance.amount,
                    createDate = installment.CreatedOn,
                    status = advance.status,
                    paymentDays = advance.paymentDays,
                    currency = currency,
                    paymentDate = advance.paymentDate,
                    issuedDate = advance.issuedDate,
                    dueDate = advance.dueDate
                };
                rentList.Add(rentModel);
            }

            return Ok(rentList);
        }


        /// <summary>
        /// Get paid rent list: all payments for the logged user's
        /// apartment, amount/date/payer
        /// </summary>
        /// <returns></returns>
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<RentPaidModel>))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
        public IHttpActionResult GetPaidRents()
        {
            Guid userCrmId;
            if (!TryGetFinanceUser(out userCrmId))
            {
                return BadRequestApiResponse(CommonConsts.E298);
            }

            var finances = financeApiRepository.GetFinances(userCrmId);
            var rents = finances.Payments;
            var currency = Currency(finances);

            List<RentPaidModel> rentList = new List<RentPaidModel>();

            foreach (var installment in rents)
            {
                var payment = MapPayment(installment, currency);
                RentPaidModel rentModel = new RentPaidModel()
                {
                    amount = installment.new_Kwotawplaty,
                    createDate = installment.CreatedOn,
                    name = payment.payerName,
                    local = installment.new_Lokal != null ? installment.new_Lokal.Name : string.Empty,
                    paymentType = payment.paymentType,
                    currency = currency,
                    date = payment.date,
                    payerName = payment.payerName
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