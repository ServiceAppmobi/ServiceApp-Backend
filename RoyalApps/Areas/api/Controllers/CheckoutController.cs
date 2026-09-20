using Braintree;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using RoyalApps.Areas.api.Filters;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Repositories.ProviderRepository;
using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.API.Repostories;
using RoyalApps.Model;
using RoyalApps.Repostories;
using Swashbuckle.Swagger.Annotations;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;

namespace RoyalApps.Areas.API
{
    /// <summary>
    /// ClientController
    /// </summary>
    //[ApiAuthorize]
    //[Multilanguage]
    //[SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(ErrorMessage))]
    //[SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(ErrorMessage))]
    public class CheckoutController : ApiControllerBase
    {
        private IBraintreeConfiguration config = new BraintreeConfiguration();

        private readonly IHomeApiRepository homeApiRepository;
        private readonly IProviderRepository providerRepository;
        private static Logger logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeApiRepository"></param>
        /// <param name="homeRepository"></param>
        /// <param name="providerRepository"></param>
        public CheckoutController(
            IHomeApiRepository homeApiRepository,
            IHomeRepository homeRepository,
            IProviderRepository providerRepository) : base(homeRepository)
        {
            this.homeApiRepository = homeApiRepository;
            this.providerRepository = providerRepository;

        }

        /// <summary>
        /// GetClientToken for braintree payment
        /// </summary>
        [HttpGet]
        //[ApiAuthorize]
        //[SwaggerResponse(HttpStatusCode.OK, null, typeof(BraintreeClientToken))]
        public IHttpActionResult GetClientToken()
        {
            return GetClientToken(null);
        }

        /// <summary>
        /// GetClientToken for braintree payment
        /// </summary>
        [HttpGet]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(BraintreeClientToken))]
        public IHttpActionResult GetClientToken(string customerId)
        {
            try
            {
                var gateway = config.GetGateway();
                var clientToken = gateway.ClientToken.Generate(new ClientTokenRequest
                {
                    CustomerId = customerId
                });
                var token = new BraintreeClientToken(clientToken);

                return Ok(token);
            }
            catch (Exception ex)
            {
                logger.Trace("Get Client Token Error: " + ex.Message + " " + ex.InnerException + ex.ToString());
                return Ok("");
            }
        }

        /// <summary>
        /// CreatePayment for braintree payment
        /// </summary>
        [HttpPost]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(BraintreeTransactionSuccess))]
        public async Task<IHttpActionResult> Checkout(BraintreePaymentRequest payment)
        {

            ExchangeRateResponse exchangeRate = await GetExchangeRate(payment.Currency);
            if (exchangeRate.Error == true)
            {
                string errorMessages = "Can't convert currency";
                return Content(HttpStatusCode.BadRequest, errorMessages);
            }

            Decimal amount = payment.Amount / 100 * (Decimal)exchangeRate.Rates["EUR"];

            var gateway = config.GetGateway();

            var request = new TransactionRequest
            {
                Amount = amount,
                //MerchantAccountId = "",
                PaymentMethodNonce = payment.Nonce,
                Options = new TransactionOptionsRequest
                {
                    SubmitForSettlement = true
                }
            };

            Result<Transaction> result = gateway.Transaction.Sale(request);
            Transaction transaction = null;

            if (result.IsSuccess())
            {
                transaction = result.Target;

            }
            else if (result.Transaction != null)
            {
                transaction = result.Transaction;
            }

            if (transaction != null)
            {
                // TODO: Add transaction history

                Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);
                ServiceOrderToTranslate serviceOrder =
                    providerRepository.GetPendingOrderDetails(new Guid(userDetail.useridcrm), payment.OrderId, Culture);

                if (serviceOrder.customerId.HasValue)
                {
                    FinanceApiRepository financeApiRepository = new FinanceApiRepository();
                    financeApiRepository.CreateInvoice(
                            new Guid(userDetail.useridcrm),
                            serviceOrder.customerId.Value,
                            amount,
                            payment.Currency,
                            payment.OrderId.ToString()
                        );
                }

                var response = new BraintreeTransactionSuccess(
                    transaction.Id,
                    transaction.Status.ToString()
                );
                return Ok(response);

            }
            else
            {
                string errorMessages = "";
                foreach (ValidationError error in result.Errors.DeepAll())
                {
                    errorMessages += "Error: " + (int)error.Code + " - " + error.Message + "\n";
                }
                return Content(HttpStatusCode.BadRequest, errorMessages);
            }
        }

        private async Task<ExchangeRateResponse> GetExchangeRate(string currency)
        {
            string openExchangeRateAppId = System.Environment.GetEnvironmentVariable("OpenExchangeRateAppId");
            if (openExchangeRateAppId == null)
            {
                openExchangeRateAppId = ConfigurationManager.AppSettings["OpenExchangeRateAppId"];
            }
            var request = HttpContext.Current.Request;
            string url = "https://openexchangerates.org/api/latest.json?base=" + currency + "&app_id=" + openExchangeRateAppId;
            ExchangeRateResponse response = new ExchangeRateResponse();
            using (var client = new HttpClient())
            {
                var exchangeRateResponse = await client.GetAsync(url);
                var responseString = await exchangeRateResponse.Content.ReadAsStringAsync();
                JObject jObject = JObject.Parse(responseString);
                response = JsonConvert.DeserializeObject<ExchangeRateResponse>(
                    responseString,
                    new JsonSerializerSettings()
                    {
                        MissingMemberHandling = MissingMemberHandling.Ignore,
                        NullValueHandling = NullValueHandling.Ignore
                    });
            }
            return response;
        }

        /// <summary>
        /// CreatePayment for braintree payment
        /// </summary>
        [HttpPost]
        //[ApiAuthorize]
        //[SwaggerResponse(HttpStatusCode.OK, null, typeof(BraintreeTransactionSuccess))]
        public IHttpActionResult CreateInvoice(BraintreePaymentRequest payment)
        {
            Aspnetuserdetails userDetail = homeApiRepository.LoggedUserDetails(UserId);

            ServiceOrderToTranslate serviceOrder =
                providerRepository.GetPendingOrderDetails(new Guid(userDetail.useridcrm), payment.OrderId, Culture);

            if (serviceOrder.customerId.HasValue)
            {
                FinanceApiRepository financeApiRepository = new FinanceApiRepository();
                financeApiRepository.CreateInvoice(
                        new Guid(UserId),
                        serviceOrder.customerId.Value,
                        100,
                        payment.Currency,
                        payment.OrderId.ToString()
                    );
            }

            return Ok();
        }

        /// <summary>
        /// Get Braintree Transaction History for braintree payment
        /// </summary>
        [HttpGet]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(List<Transaction>))]
        public IHttpActionResult GetBraintreeTransactionHistory(string customerId)
        {
            var gateway = config.GetGateway();
            //Transaction transaction = gateway.Transaction.Find(customerid);
            //Customer customer = gateway.Customer.Find("553864503");
            var request = new TransactionSearchRequest().CustomerId.Is(customerId);
            ResourceCollection<Transaction> collection = gateway.Transaction.Search(request);
            return Ok(collection);
        }
    }
}