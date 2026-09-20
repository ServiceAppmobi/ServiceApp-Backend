using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RoyalApps.Areas.api.Filters;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.api.Repositories.PaymentRepository;
using RoyalApps.Areas.API;
using RoyalApps.Areas.API.Models;
using RoyalApps.Repostories;
using Swashbuckle.Swagger.Annotations;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;
using Microsoft.Crm.Sdk.Messages;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Areas.API.Repostories;
using Stripe;
using Stripe.Checkout;
using AccountType = RoyalApps.Areas.api.Models.AccountModel.AccountType;
using HttpPostAttribute = System.Web.Http.HttpPostAttribute;
using HttpGetAttribute = System.Web.Http.HttpGetAttribute;
using RoutePrefixAttribute = System.Web.Http.RoutePrefixAttribute;
using RouteAttribute = System.Web.Http.RouteAttribute;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;

namespace RoyalApps.Areas.api.Controllers
{
    /// <summary>
    /// Payment controller
    /// </summary>
    [Multilanguage]    
    [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(API.Models.ErrorMessage))]
    [RoutePrefix("api/Payment")]
    public class PaymentController : ApiControllerBase
    {
        private readonly IStripeClient client;
        private readonly IPaymentRepository paymentRepository;
        private readonly IHomeApiRepository homeApiRepository;
        
        /// <summary>
        /// Parameterized constructor
        /// </summary>
        /// <param name="homeRepository"></param>
        /// <param name="paymentRepository"></param>
        public PaymentController(IHomeRepository homeRepository, IPaymentRepository paymentRepository, IHomeApiRepository _homeApiRepository)
            : base(homeRepository)
        {
            this.paymentRepository = paymentRepository;
            homeApiRepository = _homeApiRepository;           
            this.client = new StripeClient(CommonHelper.GetStripeKey()); 
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();            
        }      

        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(CheckPaymentResponse))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(API.Models.ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(API.Models.ErrorMessage))]
        [Route("create-payment-intent")]
        public IHttpActionResult CreatePaymentIntent(BeginPaymentRequest request)
        {
            var validationError = BeginPaymentRequest.IsValid(request);
            if (!string.IsNullOrEmpty(validationError))
                return BadRequest(validationError);

            var userDetails = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E515);
            

            var ephemeralKey = paymentRepository.GetEphemeralKey(userDetails.StripeCustomerId).data;

            var paymentResult = paymentRepository.CreatePaymentIntent(
                userDetails.StripeCustomerId,
                new Guid(userDetails.useridcrm),
                request.OrderId);
            if (paymentResult.status == CommonConsts.ERROR || paymentResult.data == null)
                return BadRequest(paymentResult.message ?? "Unable to create payment intent.");

            var paymentIntent = paymentResult.data as PaymentIntent;
            if (paymentIntent == null)
                return BadRequest("Unable to create payment intent.");

            var response = new PaymentIntentResponse()
            {
                ClientSecret = paymentIntent.ClientSecret,
                EphemeralKey = ephemeralKey.ToString(),
                CustomerId = userDetails.StripeCustomerId,
            };
            
            return Ok(response);
        }


        [HttpPost]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(CheckPaymentResponse))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(API.Models.ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(API.Models.ErrorMessage))]
        [Route("use-payment-intent/{paymentIntentId}")]
        public IHttpActionResult UsePaymentIntent(string paymentIntentId)
        {
            var userDetails = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E515);                    

            var paymentIntent = paymentRepository.UsePaymentIntent(userDetails.StripeCustomerId, new Guid(userDetails.useridcrm), paymentIntentId);

            if (paymentIntent.message != null)
            {
                var response = new ErrorPayment
                {
                    isAcceptPayment = false,
                    Message = paymentIntent.message,
                };
                return Ok(response);
            }
                

            return Ok(paymentIntent.data);
        }

        /// <summary>
        /// Return user payment methods
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(CheckPaymentResponse))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(API.Models.ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(API.Models.ErrorMessage))]
        [Route("list-payment-methods")]
        public IHttpActionResult GetListPaymentMethods()
        {
            var userDetails = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E515);

            var response = paymentRepository.LisofOfPaymentmethods(userDetails.StripeCustomerId);
            if (response == null)
                return BadRequestApiResponse(CommonConsts.E518);
            return Ok(response.data);
        }                  
      


        /// <summary>
        /// Get price info by product
        /// </summary>
        /// <param name="productId"></param>
        /// <returns></returns>
        [HttpGet]
        [ApiAuthorize]
        [SwaggerResponse(HttpStatusCode.OK, null, typeof(StripePriceInfo))]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(API.Models.ErrorMessage))]
        [Route("info-credit-card")]
        public IHttpActionResult GetPriceInfo()
        {
            var userDetails = homeApiRepository.LoggedUserDetails(UserId);
            if (userDetails == null)
                return BadRequestApiResponse(CommonConsts.E515);


            var response = paymentRepository.GetPriceInfo(userDetails.useridcrm, userDetails.StripeCustomerId);

            if (response.status == CommonConsts.ERROR)
                return BadRequestApiResponse(response.code);
            return Ok(response.data);
        }
              
      

        /// <summary>
        /// Begin payment
        /// </summary>
        /// <param name="paymentDetails"></param>
        /// <returns></returns>
        /// 
        [System.Web.Http.HttpPost]
        [Multilanguage]
        [ApiAuthorize(AccountType.ServiceProvider)]
        [SwaggerResponse(HttpStatusCode.OK, null)]
        [SwaggerResponse(HttpStatusCode.BadRequest, null, typeof(API.Models.ErrorMessage))]
        [SwaggerResponse(HttpStatusCode.Unauthorized, null, typeof(API.Models.ErrorMessage))]
        public IHttpActionResult BeginPayment(BeginPaymentRequest paymentDetails)
        {
            return Ok();
        }
    }
}