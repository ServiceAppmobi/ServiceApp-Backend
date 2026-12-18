using System;
using System.Collections.Generic;
using System.Data.Entity.Core.Metadata.Edm;
using System.Linq;
using System.Web;
using RoyalApps.Areas.api.Models.PaymentModel;
using RoyalApps.Areas.API.Models;
using RoyalApps.Areas.api.Consts;
using System.Configuration;
using System.Globalization;
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using NHibernate;
using RoyalApps.Areas.api.Helpers;
using RoyalApps.Areas.api.Models.ResponseModel;
using Stripe;
using Newtonsoft.Json.Linq;
using Xrm;
using RoyalApps.Areas.api.Models.Consts;
using RoyalApps.Areas.API.Repostories;
using RoyalApps.Data.ModelMaps;
using RoyalApps.Model;
using RoyalApps.Areas.api.Adapters;
using RoyalApps.Areas.api.Models.NotificationsModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.api.Repositories.INotificationsRepository;
using NotificationsRepositoryContract = RoyalApps.Areas.api.Repositories.INotificationsRepository.INotificationsRepository;

namespace RoyalApps.Areas.api.Repositories.PaymentRepository
{
    /// <summary>
    /// Payment repository
    /// </summary>
    public class PaymentRepository : BaseRepository, IPaymentRepository
    {
        private const string BrazilStripeProductId = "prod_ScqCtPDg6FFrTI";
        private const string MexicoStripeProductId = "prod_ScqE5gJfA4jF8T";
        private const string SpainStripeProductId = "prod_T7srRijislNbJ5";
        private const string CanadaStripeProductId = "prod_TZHtiV1u77TzmG";
        private const string UnitedStatesStripeProductId = "prod_TZI1GDPlO6xpqk";
        private const string ArgentinaStripeProductId = "prod_Td0ffurGho9GcJ";
        private const string BoliviaStripeProductId = "prod_Td0l7ETJp5Xmnd";
        private const string ChileStripeProductId = "prod_Td0ohpPdvGC0dP";
        private const string ColombiaStripeProductId = "prod_Td0rGszawYG2Ak";
        private const string EcuadorStripeProductId = "prod_Td0tbXR2mW1cH1";
        private const string GuyanaStripeProductId = "prod_Td0xSG6MNGpdpS";
        private const string ParaguayStripeProductId = "prod_Td11viscGVzs4B";
        private const string PeruStripeProductId = "prod_Td151XCoOp6j35";
        private const string SurinameStripeProductId = "prod_Td1AjqUnbAJCrY";
        private const string UruguayStripeProductId = "prod_Td1DBP35O2XMhv";
        private const string VenezuelaStripeProductId = "prod_Td1GOGF0oct5bY";
        private const string ServicePromotionProductDescription = "Service Promotion";
        private const string PromotionPurpose = "service_promotion";
        private const int PromotionValidityDays = 5;
        private readonly ISession _session;
        private readonly IHomeApiRepository _homeApiRepository;
        private readonly IServiceApiRepository _serviceApiRepository;
        private readonly NotificationsRepositoryContract _notificationsRepository;
        private readonly IPushNotificationAdapter _pushNotificationAdapter;
      
        public PaymentRepository(ISession session, IHomeApiRepository homeApiRepository, IServiceApiRepository serviceApiRepository,
            NotificationsRepositoryContract notificationsRepository, IPushNotificationAdapter pushNotificationAdapter)
        {
            _session = session;
            _homeApiRepository = homeApiRepository;
            _serviceApiRepository = serviceApiRepository;
            _notificationsRepository = notificationsRepository;
            _pushNotificationAdapter = pushNotificationAdapter;
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
        }

        /// <summary>
        /// Check payment
        /// </summary>
        /// <param name="transactionId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        public OperationResult<PaymentDetails> CheckPayment(string transactionId, CultureInfo culture)
        {
            return new OperationResult<PaymentDetails>(false, 
                new API.Models.ErrorMessage { Code = CommonConsts.E303,
                    Message = errorCodeResources.GetString($"E{CommonConsts.E303}", culture)
                });
        }

        
        /// <summary>
        /// Get product price 
        /// </summary>
        /// <param name="productId"></param>
        /// <returns></returns>
        public ResponseModel GetPriceInfo(string userCrmId, string userStripeId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == new Guid(userCrmId));

                    StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
                    var options = new ProductListOptions
                    {
                        Limit = 50,
                    };
                    var service = new ProductService();

                    var product = service.List(options).FirstOrDefault(x =>
                        x.Active == true &&
                        string.Equals(x.UnitLabel, user.new_Kraj?.Name, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase));

                    var price = product == null ? null : GetStripePrice(product.Id); 
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560); 

                    var currency = price.Currency.ToUpper();

                    var opt = new PaymentMethodListOptions
                    {
                        Customer = userStripeId,
                        Type = "card",
                    };
                    var serv = new PaymentMethodService();
                    var paymentMethod = serv.List(opt);

                    var response = new StripePriceInfo
                    {
                        Amount = PaymentConsts.ZeroDecimalCurrencies.Contains(currency)
                            ? price.UnitAmountDecimal
                            : price.UnitAmountDecimal / 100,
                        Currency = TryGetCurrencysymbols(currency),
                        ProductId = product.Id,
                        PriceId = price.Id,
                        Brand = paymentMethod.Data[0].Card.Brand,
                        Last4 = paymentMethod.Data[0].Card.Last4
                    };

                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, response);
                }
            }
        }      

        /// <summary>
        /// Create new Payment method
        /// </summary>
        /// <param name="userCrmId"></param>
        /// <returns></returns>
        public ResponseModel CreatePaymentMethod(string stripeCustomerid, PaymentMethodRequest req)
        {
            var options = new PaymentMethodCreateOptions
            {
                Type = "card",               
                Card = new PaymentMethodCardOptions
                {
                    Number = req.CardNumber,
                    ExpMonth = req.ExpMonth,
                    ExpYear = req.ExpYear,
                    Cvc = req.Cvc,
                },
            };
            var service = new PaymentMethodService();
            var response = service.Create(options);
            AttachUserPaymentMethod(stripeCustomerid, response.Id);
            return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, response);
        }
        
        /// <summary>
        /// Create payment intent
        /// </summary>
        /// <param name="stripeCustomerid"></param>
        /// <param name="data"></param>
        /// <returns></returns>
        public ResponseModel CreatePaymentIntent(string stripeCustomerid, Guid providerUserId, Guid orderId)
        {
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var accountId = svcContext.AccountSet
                        .Where(x => x.PrimaryContactId.Id == providerUserId)
                        .Select(x => x.Id)
                        .FirstOrDefault();
                    var order = svcContext.CreateQuery<new_zlecenieuslugi>()
                        .FirstOrDefault(x => x.Id == orderId);
                    // Authorized when the order is already assigned to this
                    // provider, or when it is still pending for this provider
                    // (new_z info sent to the provider account). The pending
                    // case is the acceptance checkout: the intent is created
                    // before acceptance and the order must not be accepted
                    // until the payment succeeds. An inactive info record
                    // (rejected here or accepted by another provider) does
                    // not authorize a new intent.
                    var inactiveStatuscode = new Microsoft.Xrm.Sdk.OptionSetValue((int)OrderInfoHelper.OrderInfoStatus.Inactive);
                    var isPendingForProvider = accountId != Guid.Empty && svcContext.CreateQuery<new_z>().Any(
                        x => x.new_Informacjawysanado != null
                        && x.new_Informacjawysanado.Id == accountId
                        && x.new_InformacjawysanadofirmId != null
                        && x.new_InformacjawysanadofirmId.Id == orderId
                        && (x.statuscode == null || x.statuscode.Value != inactiveStatuscode.Value));
                    var isAssignedToProvider = order != null
                        && order.new_Firmaprzyjmujacazlecenie != null
                        && order.new_Firmaprzyjmujacazlecenie.Id == accountId;
                    if (order == null || order.new_Panstwo == null || (!isPendingForProvider && !isAssignedToProvider))
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "The order or its country could not be found.");

                    var countryName = order.new_Panstwo.Name;
                    var product = GetAcceptanceProduct(countryName);
                    if (product == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "No Stripe acceptance product is configured for the order country.");

                    var price = GetStripePrice(product.Id);
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560);
                    var currency = price.Currency.ToUpper();

                    var options = new PaymentIntentCreateOptions
                    {
                        Customer = stripeCustomerid,
                        Amount = (long?)price.UnitAmountDecimal,
                        Currency = currency,
                        
                        PaymentMethodTypes = new List<string>
                        {
                            "card",
                        },
                        Metadata = new Dictionary<string, string>
                        {
                            ["order_id"] = orderId.ToString(),
                            ["provider_id"] = providerUserId.ToString(),
                            ["country"] = countryName,
                            ["purpose"] = "service_request_acceptance"
                        },
                       
                    };                   
                    var service = new PaymentIntentService();
                    var response = service.Create(options);
                   
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, new StripePaymentIntentData
                    {
                        PaymentIntent = response,
                        Amount = price.UnitAmountDecimal,
                        Currency = currency,
                        ProductId = product.Id,
                        PriceId = price.Id
                    });
                }
            }
        }

        public ResponseModel UsePaymentIntent(string stripeCustomerid, Guid userId, string paymnetIntentId)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var user = svcContext.ContactSet.SingleOrDefault(x => x.Id == userId);
                    var opt = new ProductListOptions
                    {
                        Limit = 50,
                    };
                    var serv = new ProductService();

                    var product = serv.List(opt).FirstOrDefault(x =>
                        x.Active == true &&
                        string.Equals(x.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.UnitLabel, user.new_Kraj?.Name, StringComparison.OrdinalIgnoreCase));

                    if (product == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "No Stripe acceptance product is configured for the user country.");

                    var price = GetStripePrice(product.Id);
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560);
                    var currency = price.Currency.ToUpper();
                    var options = new PaymentIntentCreateOptions
                    {
                        Customer = stripeCustomerid,
                        Amount = (long?)price.UnitAmountDecimal,
                        Currency = currency,
                        PaymentMethod = paymnetIntentId,                        
                        Confirm = true,
                        OffSession = true,
                    };

                    var service = new PaymentIntentService();
                    PaymentIntent response;
                    try
                    {
                        response = service.Create(options);
                    }
                    catch(StripeException ex)
                    {
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR,message:ex.Message);
                    }
                    
                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, response);
                }
            }
        }

        /// <summary>
        /// Create a Stripe payment intent for a paid service promotion broadcast.
        /// Recipients are recomputed from <paramref name="request"/> once Stripe confirms the payment (see <see cref="HandleStripeWebhookEvent"/>),
        /// the count returned here is only a preview for the provider.
        /// </summary>
        public ResponseModel CreatePromotionPaymentIntent(string stripeCustomerid, Guid providerUserId, SendServicePromotionRequest request)
        {
            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            {
                using (var svcContext = new XrmServiceContext(proxy))
                {
                    var provider = svcContext.ContactSet.SingleOrDefault(x => x.Id == providerUserId);
                    if (provider == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E515);

                    var countryName = provider.new_Kraj?.Name;
                    var product = GetPromotionProduct(countryName);
                    if (product == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560, message: "No Stripe service promotion product is configured for the provider country.");

                    var price = GetStripePrice(product.Id);
                    if (price == null)
                        return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560);
                    var currency = price.Currency.ToUpper();

                    var validUntil = DateTime.UtcNow.AddDays(PromotionValidityDays);
                    var metadata = new Dictionary<string, string>
                    {
                        ["purpose"] = PromotionPurpose,
                        ["provider_id"] = providerUserId.ToString(),
                        ["service_id"] = request.ServiceId.ToString(),
                        ["description"] = request.Description.Length > 500 ? request.Description.Substring(0, 500) : request.Description,
                        ["radius_km"] = request.RadiusKilometers.ToString(CultureInfo.InvariantCulture),
                        ["valid_until"] = validUntil.ToString("O", CultureInfo.InvariantCulture)
                    };
                    if (request.MaxRecipients.HasValue)
                        metadata["max_recipients"] = request.MaxRecipients.Value.ToString(CultureInfo.InvariantCulture);

                    var options = new PaymentIntentCreateOptions
                    {
                        Customer = stripeCustomerid,
                        Amount = (long?)price.UnitAmountDecimal,
                        Currency = currency,
                        PaymentMethodTypes = new List<string> { "card" },
                        Metadata = metadata,
                    };
                    var service = new PaymentIntentService();
                    var response = service.Create(options);

                    var recipientsCount = _serviceApiRepository.GetPromotionRecipients(providerUserId, request.RadiusKilometers, request.MaxRecipients).Count;

                    return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, new PromotionPaymentIntentData
                    {
                        PaymentIntent = response,
                        Amount = price.UnitAmountDecimal,
                        Currency = currency,
                        ProductId = product.Id,
                        PriceId = price.Id,
                        RecipientsCount = recipientsCount,
                        ValidUntil = validUntil
                    });
                }
            }
        }

        /// <summary>
        /// Create a PIX-only PaymentIntent for a Brazil service promotion.
        /// The existing card checkout remains unchanged. Promotion notifications
        /// are still dispatched only by the signed payment_intent.succeeded webhook.
        /// </summary>
        public ResponseModel CreatePromotionPixPaymentIntent(string stripeCustomerId, Guid providerUserId, SendServicePromotionRequest request)
        {
            if (request == null)
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                    message: "A promotion request is required.");
            if (string.IsNullOrWhiteSpace(request.TaxId))
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                    message: "Brazilian CPF/CNPJ is required for PIX.");

            var taxId = new string(request.TaxId.Where(char.IsDigit).ToArray());
            if (taxId.Length != 11 && taxId.Length != 14)
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                    message: "A valid Brazilian CPF/CNPJ is required for PIX.");

            var connection = Connection;
            using (var proxy = new OrganizationService(connection))
            using (var svcContext = new XrmServiceContext(proxy))
            {
                var provider = svcContext.ContactSet.SingleOrDefault(x => x.Id == providerUserId);
                if (provider == null)
                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E515);

                var countryName = provider.new_Kraj?.Name;
                if (!string.Equals(countryName, "Brazil", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(countryName, "Brasil", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(countryName, "BR", StringComparison.OrdinalIgnoreCase))
                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                        message: "PIX is available only for Brazil.");

                var product = GetPromotionProduct(countryName);
                if (product == null)
                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                        message: "No Stripe service promotion product is configured for Brazil.");

                var price = GetStripePrice(product.Id);
                if (price == null || !string.Equals(price.Currency, "brl", StringComparison.OrdinalIgnoreCase))
                    return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                        message: "The Brazil service promotion price must be configured in BRL.");

                var validUntil = DateTime.UtcNow.AddDays(PromotionValidityDays);
                var metadata = new Dictionary<string, string>
                {
                    ["purpose"] = PromotionPurpose,
                    ["provider_id"] = providerUserId.ToString(),
                    ["service_id"] = request.ServiceId.ToString(),
                    ["description"] = request.Description.Length > 500 ? request.Description.Substring(0, 500) : request.Description,
                    ["radius_km"] = request.RadiusKilometers.ToString(CultureInfo.InvariantCulture),
                    ["valid_until"] = validUntil.ToString("O", CultureInfo.InvariantCulture),
                    ["method"] = "pix"
                };
                if (request.MaxRecipients.HasValue)
                    metadata["max_recipients"] = request.MaxRecipients.Value.ToString(CultureInfo.InvariantCulture);

                StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
                var options = new PaymentIntentCreateOptions
                {
                    Customer = stripeCustomerId,
                    Amount = (long?)price.UnitAmountDecimal,
                    Currency = "brl",
                    PaymentMethodTypes = new List<string> { "pix" },
                    Confirm = true,
                    Metadata = metadata
                };
                options.AddExtraParam("payment_method_data[type]", "pix");
                options.AddExtraParam("payment_method_data[billing_details][name]",
                    !string.IsNullOrWhiteSpace(request.PayerName) ? request.PayerName.Trim() : "ServiceApp User");
                if (!string.IsNullOrWhiteSpace(request.PayerEmail))
                    options.AddExtraParam("payment_method_data[billing_details][email]", request.PayerEmail.Trim());
                options.AddExtraParam("payment_method_data[billing_details][tax_id]", taxId);

                var paymentIntent = new PaymentIntentService().Create(options);
                var nextAction = paymentIntent.RawJObject != null
                    ? paymentIntent.RawJObject["next_action"] as JObject : null;
                var pixDisplay = nextAction != null
                    ? nextAction["pix_display_qr_code"] as JObject : null;
                var pixCode = pixDisplay != null ? (string)pixDisplay["data"] : null;
                var qrImageUrl = pixDisplay != null
                    ? ((string)pixDisplay["image_url_png"] ?? (string)pixDisplay["image_url_svg"]) : null;
                long? expiresAt = pixDisplay != null && pixDisplay["expires_at"] != null
                    ? (long?)pixDisplay["expires_at"] : null;

                var recipientsCount = _serviceApiRepository.GetPromotionRecipients(
                    providerUserId, request.RadiusKilometers, request.MaxRecipients).Count;

                return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, new PromotionPaymentIntentData
                {
                    PaymentIntent = paymentIntent,
                    Amount = price.UnitAmountDecimal,
                    Currency = "BRL",
                    ProductId = product.Id,
                    PriceId = price.Id,
                    RecipientsCount = recipientsCount,
                    ValidUntil = validUntil,
                    PixCode = pixCode,
                    QrImageUrl = qrImageUrl,
                    PixExpiresAt = expiresAt
                });
            }
        }

        /// <summary>
        /// Verify and process a Stripe webhook event.
        /// When the event confirms a service promotion payment, notifies the nearest potential clients via push.
        /// </summary>
        public void HandleStripeWebhookEvent(string json, string stripeSignatureHeader)
        {
            var stripeEvent = EventUtility.ConstructEvent(json, stripeSignatureHeader, CommonHelper.GetStripeWebhookSecret());

            if (stripeEvent.Type != Events.PaymentIntentSucceeded)
                return;

            var paymentIntent = stripeEvent.Data.Object as PaymentIntent;
            if (paymentIntent == null || paymentIntent.Metadata == null)
                return;

            string purpose;
            if (!paymentIntent.Metadata.TryGetValue("purpose", out purpose) || purpose != PromotionPurpose)
                return;

            SendServicePromotionNotifications(paymentIntent.Metadata);
        }

        /// <summary>
        /// Recomputes the nearest potential clients for the promoted service and sends them the "ServicePromotion" push,
        /// carrying a deep-link payload the client uses to pre-fill and submit the order before it expires.
        /// </summary>
        private void SendServicePromotionNotifications(IDictionary<string, string> metadata)
        {
            var providerId = new Guid(metadata["provider_id"]);
            var serviceId = new Guid(metadata["service_id"]);
            var description = metadata.ContainsKey("description") ? metadata["description"] : string.Empty;
            var radiusKilometers = double.Parse(metadata["radius_km"], NumberStyles.Float, CultureInfo.InvariantCulture);
            int? maxRecipients = null;
            int parsedMaxRecipients;
            if (metadata.ContainsKey("max_recipients") && int.TryParse(metadata["max_recipients"], out parsedMaxRecipients))
                maxRecipients = parsedMaxRecipients;
            var validUntil = DateTime.Parse(metadata["valid_until"], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            var culture = new CultureInfo("pl-PL");
            var providerInfo = _serviceApiRepository.GetPromotionProviderInfo(providerId, serviceId, culture);
            if (providerInfo == null)
                return;

            var recipients = _serviceApiRepository.GetPromotionRecipients(providerId, radiusKilometers, maxRecipients);
            if (!recipients.Any())
                return;

            var promotionId = Guid.NewGuid();
            var message = string.Format(resourceManager.GetString("PushServicePromotionMessageText", culture) ?? "{0}: {1}. {2}",
                providerInfo.providerDisplayName, providerInfo.serviceName, description);

            foreach (var recipient in recipients)
            {
                var deviceRegistrations = _notificationsRepository.GetUserDeviceRegistrations(recipient.id);
                if (deviceRegistrations == null || !deviceRegistrations.Any())
                    continue;

                var payload = new PromotionPushPayload
                {
                    promotionId = promotionId,
                    serviceId = providerInfo.serviceId,
                    serviceName = providerInfo.serviceName,
                    providerContactId = providerInfo.providerContactId,
                    providerName = providerInfo.providerDisplayName,
                    description = description,
                    validUntil = validUntil
                };

                _pushNotificationAdapter.SendPush(deviceRegistrations, message, PushActionType.ServicePromotion,
                    Newtonsoft.Json.JsonConvert.SerializeObject(payload));
            }
        }

        private Stripe.Product GetPromotionProduct(string countryName)
        {
            var options = new ProductListOptions { Limit = 100 };
            var service = new ProductService();

            do
            {
                var products = service.List(options);
                if (!products.Any())
                    return null;

                var product = products.Data.FirstOrDefault(x =>
                    x.Active == true &&
                    string.Equals(x.Description, ServicePromotionProductDescription, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.UnitLabel, countryName, StringComparison.OrdinalIgnoreCase));

                if (product != null)
                    return product;

                options.StartingAfter = products.Last().Id;
            }
            while (true);
        }

        /// <summary>
        /// Return all payment intents methods for user
        /// </summary>
        /// <param name="userStripeId"></param>
        /// <returns></returns>
        public ResponseModel LisofOfPaymentmethods(string userStripeId)
        {
            var options = new PaymentMethodListOptions
            {
                Customer = userStripeId,
                Type = "card",
            };
            var service = new PaymentMethodService();
            var paymentMethods = service.List(options);
             return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, paymentMethods);
        }


        /// <summary>
        /// Update user default payment after payment
        /// </summary>
        /// <param name="userStripeId"></param>
        /// <param name="paymentMethod"></param>
        /// <returns></returns>
        public ResponseModel AttachUserPaymentMethod(string userStripeId, string paymentMethod)
        {           
            var options = new PaymentMethodAttachOptions
            {
               Customer = userStripeId,
            };
            var service = new PaymentMethodService();
            
            return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, service.Attach(paymentMethod, options));
        }

        /// <summary>
        /// return ephemeral key for user
        /// </summary>
        /// <returns></returns>
        public ResponseModel GetEphemeralKey(string stripeCustomerId)
        {
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var ephemeralKeyOptions = new EphemeralKeyCreateOptions
            {
                Customer = stripeCustomerId,
                StripeVersion = "2020-08-27",
            };

            var service = new EphemeralKeyService();
            var response = service.Create(ephemeralKeyOptions);
            var secret = response.RawJObject?["secret"]?.ToString();
            return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, secret);
        }


        /// <summary>
        /// Get information about product by Name
        /// </summary>
        /// <param name="productName"></param>
        /// <returns></returns>
        public Price GetStripePrice(string productId)
        {
            var options = new PriceListOptions()
            {
                Limit = 50
            };
            options.AddExpand("data.product");

            var service = new PriceService();

            Price price = null;

            do
            {
                var prices = service.List(options);
                if (!prices.Any())
                    break;

                price = prices.Data
                    .FirstOrDefault(p => p.Active == true && p.Product.Id == productId);

                options.StartingAfter = prices.Last().Id;

            } while (price == null);

            return price;
        }

        private Stripe.Product GetAcceptanceProduct(string countryName)
        {
            if (string.Equals(countryName, "Brazil", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Brasil", StringComparison.OrdinalIgnoreCase))
            {
                return GetConfiguredAcceptanceProduct(BrazilStripeProductId);
            }

            if (string.Equals(countryName, "Mexico", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "México", StringComparison.OrdinalIgnoreCase))
            {
                return GetConfiguredAcceptanceProduct(MexicoStripeProductId);
            }

            var configuredProductId = GetConfiguredProductId(countryName);
            if (configuredProductId != null)
                return GetConfiguredAcceptanceProduct(configuredProductId);

            var options = new ProductListOptions { Limit = 100 };
            var service = new ProductService();

            do
            {
                var products = service.List(options);
                if (!products.Any())
                    return null;

                var product = products.Data.FirstOrDefault(x =>
                    x.Active == true &&
                    string.Equals(x.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.UnitLabel, countryName, StringComparison.OrdinalIgnoreCase));

                if (product != null)
                    return product;

                options.StartingAfter = products.Last().Id;
            }
            while (true);
        }

        private string GetConfiguredProductId(string countryName)
        {
            if (string.Equals(countryName, "Spain", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "España", StringComparison.OrdinalIgnoreCase)) return SpainStripeProductId;
            if (string.Equals(countryName, "Canada", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Canadá", StringComparison.OrdinalIgnoreCase)) return CanadaStripeProductId;
            if (string.Equals(countryName, "USA", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "United States", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "United States of America", StringComparison.OrdinalIgnoreCase)) return UnitedStatesStripeProductId;
            if (string.Equals(countryName, "Argentina", StringComparison.OrdinalIgnoreCase)) return ArgentinaStripeProductId;
            if (string.Equals(countryName, "Bolivia", StringComparison.OrdinalIgnoreCase)) return BoliviaStripeProductId;
            if (string.Equals(countryName, "Chile", StringComparison.OrdinalIgnoreCase)) return ChileStripeProductId;
            if (string.Equals(countryName, "Colombia", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Colombie", StringComparison.OrdinalIgnoreCase)) return ColombiaStripeProductId;
            if (string.Equals(countryName, "Ecuador", StringComparison.OrdinalIgnoreCase)) return EcuadorStripeProductId;
            if (string.Equals(countryName, "Guyana", StringComparison.OrdinalIgnoreCase)) return GuyanaStripeProductId;
            if (string.Equals(countryName, "Paraguay", StringComparison.OrdinalIgnoreCase)) return ParaguayStripeProductId;
            if (string.Equals(countryName, "Peru", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(countryName, "Perú", StringComparison.OrdinalIgnoreCase)) return PeruStripeProductId;
            if (string.Equals(countryName, "Suriname", StringComparison.OrdinalIgnoreCase)) return SurinameStripeProductId;
            if (string.Equals(countryName, "Uruguay", StringComparison.OrdinalIgnoreCase)) return UruguayStripeProductId;
            if (string.Equals(countryName, "Venezuela", StringComparison.OrdinalIgnoreCase)) return VenezuelaStripeProductId;

            return null;
        }

        private Stripe.Product GetConfiguredAcceptanceProduct(string productId)
        {
            var productService = new ProductService();
            var product = productService.Get(productId);

            return product != null && product.Active &&
                   string.Equals(product.Description, "Acceptance of an Service Request", StringComparison.OrdinalIgnoreCase)
                ? product
                : null;
        }

        private const string AcceptancePurpose = "service_request_acceptance";

        /// <summary>
        /// Return the provider's Stripe customer id, creating and persisting
        /// a Stripe customer first when the account has none (or it was
        /// deleted in Stripe), mirroring AccountRepository.AddUser.
        /// </summary>
        public string EnsureStripeCustomer(Aspnetuserdetails userDetails)
        {
            if (userDetails == null)
                return null;

            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var service = new CustomerService();

            if (!string.IsNullOrWhiteSpace(userDetails.StripeCustomerId))
            {
                try
                {
                    var existing = service.Get(userDetails.StripeCustomerId);
                    var deletedToken = existing != null && existing.RawJObject != null
                        ? existing.RawJObject["deleted"] : null;
                    var isDeleted = deletedToken != null
                        && deletedToken.Type == JTokenType.Boolean
                        && (bool)deletedToken;
                    if (existing != null && !isDeleted)
                        return existing.Id;
                }
                catch (StripeException ex)
                {
                    if (ex.StripeError == null
                        || !string.Equals(ex.StripeError.Code, "resource_missing", StringComparison.OrdinalIgnoreCase))
                        throw;
                    // Stored customer no longer exists in Stripe: create a new one below.
                }
            }

            var name = ((userDetails.username ?? string.Empty) + " " + (userDetails.usersurname ?? string.Empty)).Trim();
            var options = new CustomerCreateOptions();
            if (!string.IsNullOrWhiteSpace(name))
                options.Name = name;
            if (!string.IsNullOrWhiteSpace(userDetails.useremail))
                options.Email = userDetails.useremail;
            if (!string.IsNullOrWhiteSpace(userDetails.userphone))
                options.Phone = userDetails.userphone;

            var customer = service.Create(options);
            if (customer == null || string.IsNullOrWhiteSpace(customer.Id))
                return null;

            try
            {
                using (var tran = _session.BeginTransaction())
                {
                    userDetails.StripeCustomerId = customer.Id;
                    _session.Update(userDetails);
                    tran.Commit();
                }
            }
            catch (Exception)
            {
                // The customer exists in Stripe and can be used for this
                // checkout even if persisting its id failed; the next
                // checkout will ensure a customer again.
                userDetails.StripeCustomerId = customer.Id;
            }

            return customer.Id;
        }

        /// <summary>
        /// Current acceptance-fee price for an order country, or null when no
        /// Stripe acceptance product/price is configured for it.
        /// </summary>
        public AcceptancePriceInfo GetAcceptancePrice(string countryName)
        {
            if (string.IsNullOrWhiteSpace(countryName))
                return null;

            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var product = GetAcceptanceProduct(countryName);
            if (product == null)
                return null;

            var price = GetStripePrice(product.Id);
            if (price == null || !price.UnitAmountDecimal.HasValue || price.UnitAmountDecimal.Value <= 0)
                return null;

            return new AcceptancePriceInfo
            {
                AmountMinor = (long)price.UnitAmountDecimal.Value,
                Currency = (price.Currency ?? string.Empty).ToUpperInvariant(),
                ProductId = product.Id,
                PriceId = price.Id,
                CountryName = countryName
            };
        }

        /// <summary>
        /// Create a separate PIX PaymentIntent for the acceptance fee of a
        /// Brazil/BRL order, following the Receptionist CreatePix pattern.
        /// The card intent from AcceptanceCheckout stays untouched; the apps
        /// verify with that original acceptanceId, so
        /// <see cref="VerifyAcceptancePayment"/> also looks for this PIX
        /// intent on the same Stripe customer.
        /// </summary>
        public ResponseModel CreateAcceptancePixPaymentIntent(string stripeCustomerId, Guid providerUserId, Guid orderId,
            string countryName, string payerName, string payerEmail, string taxId)
        {
            var price = GetAcceptancePrice(countryName);
            if (price == null)
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                    message: "No Stripe acceptance product is configured for the order country.");
            if (!string.Equals(price.Currency, "BRL", StringComparison.OrdinalIgnoreCase))
                return ResponseHelper.CreateResponseModel(CommonConsts.ERROR, CommonConsts.E560,
                    message: "PIX is only available for Brazil (BRL) orders.");

            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var options = new PaymentIntentCreateOptions
            {
                Amount = price.AmountMinor,
                Currency = "brl",
                Customer = stripeCustomerId,
                PaymentMethodTypes = new List<string> { "pix" },
                Confirm = true,
                Metadata = new Dictionary<string, string>
                {
                    ["purpose"] = AcceptancePurpose,
                    ["order_id"] = orderId.ToString(),
                    ["provider_id"] = providerUserId.ToString(),
                    ["country"] = countryName,
                    ["method"] = "pix"
                }
            };
            options.AddExtraParam("payment_method_data[type]", "pix");
            options.AddExtraParam("payment_method_data[billing_details][name]",
                !string.IsNullOrWhiteSpace(payerName) ? payerName : "ServiceApp User");
            if (!string.IsNullOrWhiteSpace(payerEmail))
                options.AddExtraParam("payment_method_data[billing_details][email]", payerEmail);
            if (!string.IsNullOrWhiteSpace(taxId))
                options.AddExtraParam("payment_method_data[billing_details][tax_id]", new string(taxId.Where(char.IsDigit).ToArray()));

            var paymentIntent = new PaymentIntentService().Create(options);

            string pixCode = string.Empty;
            string qrImageUrl = null;
            long? expiresAt = null;
            var nextAction = paymentIntent.RawJObject != null
                ? paymentIntent.RawJObject["next_action"] as JObject : null;
            var pixDisplay = nextAction != null
                ? nextAction["pix_display_qr_code"] as JObject : null;
            if (pixDisplay != null)
            {
                pixCode = (string)pixDisplay["data"] ?? string.Empty;
                qrImageUrl = (string)pixDisplay["image_url_png"] ?? (string)pixDisplay["image_url_svg"];
                if (pixDisplay["expires_at"] != null)
                    expiresAt = (long)pixDisplay["expires_at"];
            }

            return ResponseHelper.CreateResponseModel(CommonConsts.OK, null, null, new AcceptancePixData
            {
                PaymentIntent = paymentIntent,
                PixCode = pixCode,
                QrImageUrl = qrImageUrl,
                ExpiresAt = expiresAt,
                AmountMinor = price.AmountMinor,
                Currency = price.Currency
            });
        }

        /// <summary>
        /// Check whether the acceptance fee for an order was truly paid.
        /// Only a succeeded PaymentIntent whose metadata binds it to this
        /// order and provider (provider_id, or the provider's Stripe
        /// customer for intents created before provider_id existed) and
        /// whose amount/currency match the current acceptance price counts
        /// as paid. Because the apps verify a PIX payment with the original
        /// card acceptanceId, the provider's Stripe customer is also searched
        /// for a succeeded matching intent (the PIX one).
        /// </summary>
        public AcceptanceVerifyResult VerifyAcceptancePayment(string acceptanceId, string stripeCustomerId,
            Guid providerUserId, Guid orderId, string countryName)
        {
            var price = GetAcceptancePrice(countryName);
            if (price == null)
            {
                return new AcceptanceVerifyResult
                {
                    Outcome = "invalid",
                    Message = "No Stripe acceptance product is configured for the order country."
                };
            }

            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var service = new PaymentIntentService();

            var givenFound = false;
            var givenBindingMatches = false;
            var givenAmountMismatch = false;
            string givenStatus = null;

            if (!string.IsNullOrWhiteSpace(acceptanceId))
            {
                PaymentIntent given = null;
                try
                {
                    given = service.Get(acceptanceId.Trim());
                }
                catch (StripeException)
                {
                    given = null;
                }

                if (given != null)
                {
                    givenFound = true;
                    givenStatus = given.Status;
                    givenBindingMatches = AcceptanceBindingMatches(given, stripeCustomerId, providerUserId, orderId);
                    if (givenBindingMatches
                        && string.Equals(given.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
                    {
                        if (AcceptanceAmountMatches(given, price))
                        {
                            return new AcceptanceVerifyResult
                            {
                                Outcome = "paid",
                                PaymentIntentId = given.Id,
                                PaymentIntentStatus = given.Status
                            };
                        }
                        givenAmountMismatch = true;
                    }
                }
            }

            // PIX fallback: the PIX intent is a different PaymentIntent than
            // the card acceptanceId the apps verify with.
            var paidIntent = FindSucceededAcceptanceIntent(service, stripeCustomerId, providerUserId, orderId, price);
            if (paidIntent != null)
            {
                return new AcceptanceVerifyResult
                {
                    Outcome = "paid",
                    PaymentIntentId = paidIntent.Id,
                    PaymentIntentStatus = paidIntent.Status
                };
            }

            if (givenAmountMismatch)
            {
                return new AcceptanceVerifyResult
                {
                    Outcome = "invalid",
                    PaymentIntentStatus = givenStatus,
                    Message = "The acceptance payment amount does not match the current acceptance fee."
                };
            }

            if (givenBindingMatches)
            {
                return new AcceptanceVerifyResult
                {
                    Outcome = "pending",
                    PaymentIntentStatus = givenStatus,
                    Message = "Payment not completed yet."
                };
            }

            if (string.IsNullOrWhiteSpace(acceptanceId))
            {
                return new AcceptanceVerifyResult
                {
                    Outcome = "pending",
                    Message = "Payment not completed yet."
                };
            }

            return new AcceptanceVerifyResult
            {
                Outcome = "invalid",
                PaymentIntentStatus = givenStatus,
                Message = givenFound
                    ? "The acceptance payment does not match this order."
                    : "Acceptance payment not found."
            };
        }

        /// <summary>
        /// Cancel the acceptance PaymentIntent when it is cancelable and its
        /// metadata binds it to this order/provider. Other still-payable
        /// acceptance intents for the same order/provider (e.g. an unpaid
        /// PIX intent) are cancelled too. A succeeded intent is left alone
        /// and an accepted order is never un-accepted here.
        /// </summary>
        public AcceptanceCancelResult CancelAcceptancePayment(string acceptanceId, string stripeCustomerId,
            Guid providerUserId, Guid orderId)
        {
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var service = new PaymentIntentService();

            string resultStatus = "canceled";

            if (!string.IsNullOrWhiteSpace(acceptanceId))
            {
                PaymentIntent given = null;
                try
                {
                    given = service.Get(acceptanceId.Trim());
                }
                catch (StripeException)
                {
                    given = null;
                }

                if (given == null)
                {
                    return new AcceptanceCancelResult
                    {
                        Success = false,
                        Status = "not_found",
                        Message = "Acceptance payment not found."
                    };
                }

                if (!AcceptanceBindingMatches(given, stripeCustomerId, providerUserId, orderId))
                {
                    return new AcceptanceCancelResult
                    {
                        Success = false,
                        Status = "invalid",
                        Message = "The acceptance payment does not match this order."
                    };
                }

                resultStatus = CancelIfCancelable(service, given);
            }

            // Best effort: also cancel any other still-payable acceptance
            // intent for this order/provider on the same Stripe customer.
            if (!string.IsNullOrWhiteSpace(stripeCustomerId))
            {
                try
                {
                    var intents = service.List(new PaymentIntentListOptions
                    {
                        Customer = stripeCustomerId,
                        Limit = 100
                    });
                    foreach (var intent in intents.Data)
                    {
                        if (string.Equals(intent.Id, acceptanceId, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (AcceptanceBindingMatches(intent, stripeCustomerId, providerUserId, orderId))
                            CancelIfCancelable(service, intent);
                    }
                }
                catch (Exception)
                {
                    // Cancelling the extra intents must not fail the request.
                }
            }

            return new AcceptanceCancelResult { Success = true, Status = resultStatus };
        }

        private PaymentIntent FindSucceededAcceptanceIntent(PaymentIntentService service, string stripeCustomerId,
            Guid providerUserId, Guid orderId, AcceptancePriceInfo price)
        {
            if (string.IsNullOrWhiteSpace(stripeCustomerId))
                return null;

            try
            {
                var intents = service.List(new PaymentIntentListOptions
                {
                    Customer = stripeCustomerId,
                    Limit = 100
                });
                foreach (var intent in intents.Data)
                {
                    if (string.Equals(intent.Status, "succeeded", StringComparison.OrdinalIgnoreCase)
                        && AcceptanceBindingMatches(intent, stripeCustomerId, providerUserId, orderId)
                        && AcceptanceAmountMatches(intent, price))
                    {
                        return intent;
                    }
                }
            }
            catch (Exception)
            {
                // The given intent was already checked; a failed search only
                // means no additional paid intent could be confirmed.
            }
            return null;
        }

        private string CancelIfCancelable(PaymentIntentService service, PaymentIntent intent)
        {
            if (string.Equals(intent.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
                return "succeeded";
            if (string.Equals(intent.Status, "canceled", StringComparison.OrdinalIgnoreCase))
                return "canceled";

            try
            {
                var canceled = service.Cancel(intent.Id);
                return canceled != null && !string.IsNullOrWhiteSpace(canceled.Status)
                    ? canceled.Status : "canceled";
            }
            catch (StripeException)
            {
                // e.g. already processing/succeeded in the meantime: report
                // the last known status instead of failing the cancel call.
                return intent.Status;
            }
        }

        private bool AcceptanceBindingMatches(PaymentIntent intent, string stripeCustomerId,
            Guid providerUserId, Guid orderId)
        {
            if (intent == null || intent.Metadata == null)
                return false;

            string purpose;
            string metadataOrderId;
            if (!intent.Metadata.TryGetValue("purpose", out purpose)
                || !string.Equals(purpose, AcceptancePurpose, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!intent.Metadata.TryGetValue("order_id", out metadataOrderId)
                || !string.Equals(metadataOrderId, orderId.ToString(), StringComparison.OrdinalIgnoreCase))
                return false;

            // The intent must belong to this provider's Stripe customer when
            // both are known.
            if (!string.IsNullOrWhiteSpace(intent.CustomerId)
                && !string.IsNullOrWhiteSpace(stripeCustomerId)
                && !string.Equals(intent.CustomerId, stripeCustomerId, StringComparison.OrdinalIgnoreCase))
                return false;

            string metadataProviderId;
            if (intent.Metadata.TryGetValue("provider_id", out metadataProviderId)
                && !string.IsNullOrWhiteSpace(metadataProviderId))
            {
                return string.Equals(metadataProviderId, providerUserId.ToString(), StringComparison.OrdinalIgnoreCase);
            }

            // Intents created before provider_id metadata existed are bound
            // to the provider through the Stripe customer instead.
            return !string.IsNullOrWhiteSpace(intent.CustomerId)
                && !string.IsNullOrWhiteSpace(stripeCustomerId)
                && string.Equals(intent.CustomerId, stripeCustomerId, StringComparison.OrdinalIgnoreCase);
        }

        private bool AcceptanceAmountMatches(PaymentIntent intent, AcceptancePriceInfo price)
        {
            return intent.Amount == price.AmountMinor
                && string.Equals(intent.Currency, price.Currency, StringComparison.OrdinalIgnoreCase);
        }


        private const string PresupuestoPurpose = "presupuesto";

        // Server price catalogue for Presupuesto + Garantía + Manual de
        // Uso, mirroring docs.serviceapp.mobi (Social-Groups-Bot
        // generate_docs_seo.py COUNTRIES) and the apps (INICIO 1
        // documento 2.99 USD, COMPLETO 3 documentos 9.99 USD).
        // Amounts are Stripe minor units: CLP is zero-decimal, the
        // rest are hundredths (COP 7.900 pesos = 790000 centavos).
        // CountryCode, Currency, InicioMinor, CompletoMinor.
        private static readonly string[][] PresupuestoCatalogue =
        {
            new[] { "BR", "BRL", "1490", "4990" },
            new[] { "CL", "CLP", "1990", "7990" },
            new[] { "CO", "COP", "790000", "2990000" },
            new[] { "PE", "PEN", "790", "2990" },
            new[] { "UY", "UYU", "9900", "39900" },
            // AR, BO, EC, GY, PY, SR, VE and every other/unknown
            // country pay the USD price shown in the apps.
            new[] { "", "USD", "299", "999" }
        };

        /// <summary>
        /// Server-side Presupuesto price for a plan/country. A
        /// configured Stripe price id (AppSettings/environment
        /// Presupuesto_Price_Inicio[_CC] / Presupuesto_Price_Completo[_CC])
        /// wins, then a matching active one-time Price on a
        /// Presupuesto/ServiceApp Docs product in the Stripe catalogue
        /// (the docs.serviceapp.mobi products), then the server price
        /// catalogue above. The client never sets the amount.
        /// </summary>
        public PresupuestoPriceInfo GetPresupuestoPrice(string plan, int? documentCount, string country)
        {
            string normalizedPlan;
            int normalizedCount;
            if (!TryNormalizePresupuestoPlan(plan, documentCount, out normalizedPlan, out normalizedCount))
                return null;

            var countryCode = NormalizePresupuestoCountry(country);
            var catalogue = PresupuestoCataloguePrice(normalizedPlan, normalizedCount, countryCode);

            var configured = ConfiguredPresupuestoPrice(normalizedPlan, normalizedCount, countryCode);
            if (configured != null)
                return configured;

            var discovered = DiscoverPresupuestoStripePrice(catalogue);
            return discovered ?? catalogue;
        }

        public PresupuestoPaymentData CreatePresupuestoPaymentIntent(string stripeCustomerId, Guid providerUserId,
            PresupuestoPriceInfo price, string companyEmail, string clientEmail,
            string documentNumber, string trade)
        {
            if (price == null || string.IsNullOrWhiteSpace(stripeCustomerId))
                return null;

            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var metadata = new Dictionary<string, string>
            {
                ["purpose"] = PresupuestoPurpose,
                ["provider_id"] = providerUserId.ToString(),
                ["user_id"] = providerUserId.ToString(),
                ["plan"] = price.Plan,
                ["document_count"] = price.DocumentCount.ToString(CultureInfo.InvariantCulture),
                ["country_code"] = price.CountryCode ?? string.Empty,
                ["amount_minor"] = price.AmountMinor.ToString(CultureInfo.InvariantCulture),
                ["currency"] = price.Currency,
                ["price_source"] = price.Source ?? "catalogue",
                ["company_email"] = TruncateMetadata(companyEmail),
                ["client_email"] = TruncateMetadata(clientEmail),
                ["document_number"] = TruncateMetadata(documentNumber),
                ["trade"] = TruncateMetadata(trade)
            };
            if (!string.IsNullOrWhiteSpace(price.ProductId))
                metadata["product_id"] = price.ProductId;
            if (!string.IsNullOrWhiteSpace(price.PriceId))
                metadata["price_id"] = price.PriceId;

            var options = new PaymentIntentCreateOptions
            {
                Amount = price.AmountMinor,
                Currency = price.Currency.ToLowerInvariant(),
                Customer = stripeCustomerId,
                PaymentMethodTypes = new List<string> { "card" },
                Description = "ServiceApp Presupuesto " + price.Plan
                    + " (" + price.DocumentCount + (price.DocumentCount == 1 ? " documento" : " documentos") + ")",
                Metadata = metadata
            };
            if (!string.IsNullOrWhiteSpace(companyEmail))
                options.ReceiptEmail = companyEmail.Trim();

            var paymentIntent = new PaymentIntentService().Create(options);
            return new PresupuestoPaymentData { PaymentIntent = paymentIntent, Price = price };
        }

        /// <summary>
        /// Only a succeeded PaymentIntent whose server-written metadata
        /// binds it to this provider (purpose=presupuesto, provider_id,
        /// and the provider's Stripe customer when known) and whose
        /// amount/currency match the price bound at creation counts as
        /// paid. Idempotent: the same paid intent verifies again.
        /// </summary>
        public PresupuestoVerifyResult VerifyPresupuestoPayment(string paymentIntentId, string stripeCustomerId,
            Guid providerUserId)
        {
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            PaymentIntent intent = null;
            try
            {
                intent = new PaymentIntentService().Get(paymentIntentId.Trim());
            }
            catch (StripeException)
            {
                intent = null;
            }

            if (intent == null)
            {
                return new PresupuestoVerifyResult
                {
                    Outcome = "invalid",
                    Message = "Presupuesto payment not found."
                };
            }

            PresupuestoPriceInfo price;
            if (!PresupuestoBindingMatches(intent, stripeCustomerId, providerUserId, out price))
            {
                return new PresupuestoVerifyResult
                {
                    Outcome = "invalid",
                    PaymentIntentId = intent.Id,
                    PaymentIntentStatus = intent.Status,
                    Message = "The Presupuesto payment does not match this provider or plan."
                };
            }

            if (!string.Equals(intent.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                return new PresupuestoVerifyResult
                {
                    Outcome = "pending",
                    PaymentIntentId = intent.Id,
                    PaymentIntentStatus = intent.Status,
                    Price = price,
                    Message = "Payment not completed yet."
                };
            }

            if (intent.Amount != price.AmountMinor
                || !string.Equals(intent.Currency, price.Currency, StringComparison.OrdinalIgnoreCase))
            {
                return new PresupuestoVerifyResult
                {
                    Outcome = "invalid",
                    PaymentIntentId = intent.Id,
                    PaymentIntentStatus = intent.Status,
                    Message = "The Presupuesto payment amount does not match the plan price."
                };
            }

            return new PresupuestoVerifyResult
            {
                Outcome = "paid",
                PaymentIntentId = intent.Id,
                PaymentIntentStatus = intent.Status,
                Price = price,
                CompanyEmail = MetadataValue(intent, "company_email"),
                ClientEmail = MetadataValue(intent, "client_email"),
                DocumentNumber = MetadataValue(intent, "document_number")
            };
        }

        public PresupuestoCancelResult CancelPresupuestoPayment(string paymentIntentId, string stripeCustomerId,
            Guid providerUserId)
        {
            StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
            var service = new PaymentIntentService();
            PaymentIntent intent = null;
            try
            {
                intent = service.Get(paymentIntentId.Trim());
            }
            catch (StripeException)
            {
                intent = null;
            }

            if (intent == null)
                return new PresupuestoCancelResult { Success = false, Status = "not_found", Message = "Presupuesto payment not found." };

            PresupuestoPriceInfo price;
            if (!PresupuestoBindingMatches(intent, stripeCustomerId, providerUserId, out price))
                return new PresupuestoCancelResult { Success = false, Status = "invalid", Message = "The Presupuesto payment does not match this provider." };

            return new PresupuestoCancelResult { Success = true, Status = CancelIfCancelable(service, intent) };
        }

        private bool PresupuestoBindingMatches(PaymentIntent intent, string stripeCustomerId,
            Guid providerUserId, out PresupuestoPriceInfo price)
        {
            price = null;
            if (intent == null || intent.Metadata == null)
                return false;
            if (!string.Equals(MetadataValue(intent, "purpose"), PresupuestoPurpose, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.Equals(MetadataValue(intent, "provider_id"), providerUserId.ToString(), StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrWhiteSpace(intent.CustomerId)
                && !string.IsNullOrWhiteSpace(stripeCustomerId)
                && !string.Equals(intent.CustomerId, stripeCustomerId, StringComparison.OrdinalIgnoreCase))
                return false;

            string plan;
            int documentCount;
            int metadataCount;
            if (!int.TryParse(MetadataValue(intent, "document_count"), out metadataCount)
                || !TryNormalizePresupuestoPlan(MetadataValue(intent, "plan"), metadataCount, out plan, out documentCount))
                return false;

            long amountMinor;
            var currency = MetadataValue(intent, "currency");
            if (!long.TryParse(MetadataValue(intent, "amount_minor"), out amountMinor)
                || amountMinor <= 0 || string.IsNullOrWhiteSpace(currency))
                return false;

            var countryCode = NormalizePresupuestoCountry(MetadataValue(intent, "country_code"));
            var source = MetadataValue(intent, "price_source");
            var priceId = MetadataValue(intent, "price_id");
            if (string.Equals(source, "catalogue", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(source))
            {
                // Catalogue-priced intents must still match the server
                // catalogue for their plan/country exactly.
                var catalogue = PresupuestoCataloguePrice(plan, documentCount, countryCode);
                if (catalogue.AmountMinor != amountMinor
                    || !string.Equals(catalogue.Currency, currency, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            else if (string.IsNullOrWhiteSpace(priceId))
            {
                // Stripe-priced intents must name the Price they used.
                return false;
            }

            price = new PresupuestoPriceInfo
            {
                Plan = plan,
                DocumentCount = documentCount,
                CountryCode = countryCode,
                AmountMinor = amountMinor,
                Currency = currency.ToUpperInvariant(),
                ProductId = MetadataValue(intent, "product_id"),
                PriceId = priceId,
                Source = source
            };
            return true;
        }

        private PresupuestoPriceInfo PresupuestoCataloguePrice(string plan, int documentCount, string countryCode)
        {
            foreach (var row in PresupuestoCatalogue)
            {
                if (string.Equals(row[0], countryCode, StringComparison.OrdinalIgnoreCase))
                {
                    return new PresupuestoPriceInfo
                    {
                        Plan = plan,
                        DocumentCount = documentCount,
                        CountryCode = countryCode,
                        Currency = row[1],
                        AmountMinor = long.Parse(plan == "COMPLETO" ? row[3] : row[2], CultureInfo.InvariantCulture),
                        Source = "catalogue"
                    };
                }
            }
            // Unreachable: the USD row has an empty country code and
            // NormalizePresupuestoCountry maps unknown countries to "".
            return new PresupuestoPriceInfo
            {
                Plan = plan,
                DocumentCount = documentCount,
                CountryCode = string.Empty,
                Currency = "USD",
                AmountMinor = plan == "COMPLETO" ? 999 : 299,
                Source = "catalogue"
            };
        }

        private PresupuestoPriceInfo ConfiguredPresupuestoPrice(string plan, int documentCount, string countryCode)
        {
            var names = new List<string>();
            if (!string.IsNullOrWhiteSpace(countryCode))
                names.Add("Presupuesto_Price_" + plan + "_" + countryCode);
            names.Add("Presupuesto_Price_" + plan);
            names.Add("PresupuestoPrice" + (plan == "COMPLETO" ? "Completo" : "Inicio"));

            foreach (var name in names)
            {
                var value = ConfigurationManager.AppSettings[name]
                    ?? Environment.GetEnvironmentVariable(name)
                    ?? Environment.GetEnvironmentVariable(name.ToUpperInvariant());
                if (string.IsNullOrWhiteSpace(value)
                    || value.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0
                    || value.Trim().StartsWith("__", StringComparison.Ordinal))
                    continue;

                var priceId = value.Trim();
                if (!priceId.StartsWith("price_", StringComparison.Ordinal))
                    continue;

                try
                {
                    StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
                    var stripePrice = new PriceService().Get(priceId);
                    var resolved = PresupuestoPriceFromStripePrice(stripePrice, plan, documentCount, countryCode, "configured_price");
                    if (resolved != null)
                        return resolved;
                }
                catch (Exception)
                {
                    // A broken configured id must not block payment;
                    // catalogue discovery/fallback still applies.
                }
            }
            return null;
        }

        // Find the docs.serviceapp.mobi Presupuesto product in the
        // Stripe catalogue and its active one-time Price matching the
        // server catalogue amount/currency for this plan/country, so
        // the charge uses the existing Stripe Price. Any failure or
        // no exact match returns null and the catalogue price is used.
        private PresupuestoPriceInfo DiscoverPresupuestoStripePrice(PresupuestoPriceInfo catalogue)
        {
            try
            {
                StripeConfiguration.ApiKey = CommonHelper.GetStripeKey();
                var productService = new ProductService();
                var priceService = new PriceService();
                var options = new ProductListOptions { Limit = 100 };

                do
                {
                    var products = productService.List(options);
                    if (!products.Any())
                        return null;

                    foreach (var product in products.Data)
                    {
                        if (product == null || !product.Active || !IsPresupuestoProduct(product))
                            continue;

                        var prices = priceService.List(new PriceListOptions
                        {
                            Product = product.Id,
                            Active = true,
                            Limit = 100
                        });
                        foreach (var stripePrice in prices.Data)
                        {
                            var resolved = PresupuestoPriceFromStripePrice(
                                stripePrice, catalogue.Plan, catalogue.DocumentCount, catalogue.CountryCode, "stripe_price");
                            if (resolved != null
                                && resolved.AmountMinor == catalogue.AmountMinor
                                && string.Equals(resolved.Currency, catalogue.Currency, StringComparison.OrdinalIgnoreCase))
                                return resolved;
                        }
                    }

                    options.StartingAfter = products.Last().Id;
                }
                while (true);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool IsPresupuestoProduct(Stripe.Product product)
        {
            var text = ((product.Name ?? string.Empty) + " " + (product.Description ?? string.Empty)).ToLowerInvariant();
            return text.Contains("presupuesto")
                || text.Contains("orçamento")
                || text.Contains("orcamento")
                || text.Contains("serviceapp docs")
                || text.Contains("docs.serviceapp");
        }

        private static PresupuestoPriceInfo PresupuestoPriceFromStripePrice(Price stripePrice,
            string plan, int documentCount, string countryCode, string source)
        {
            if (stripePrice == null || !stripePrice.Active || stripePrice.Recurring != null
                || !stripePrice.UnitAmountDecimal.HasValue || stripePrice.UnitAmountDecimal.Value <= 0
                || string.IsNullOrWhiteSpace(stripePrice.Currency))
                return null;

            string productId = stripePrice.Product != null ? stripePrice.Product.Id : null;
            if (string.IsNullOrWhiteSpace(productId) && stripePrice.RawJObject != null)
            {
                var productToken = stripePrice.RawJObject["product"];
                productId = productToken != null && productToken.Type == JTokenType.String
                    ? (string)productToken
                    : (productToken != null ? (string)productToken["id"] : null);
            }

            return new PresupuestoPriceInfo
            {
                Plan = plan,
                DocumentCount = documentCount,
                CountryCode = countryCode,
                AmountMinor = (long)stripePrice.UnitAmountDecimal.Value,
                Currency = stripePrice.Currency.ToUpperInvariant(),
                ProductId = productId,
                PriceId = stripePrice.Id,
                Source = source
            };
        }

        private static bool TryNormalizePresupuestoPlan(string plan, int? documentCount,
            out string normalizedPlan, out int normalizedCount)
        {
            normalizedPlan = null;
            normalizedCount = 0;
            var value = (plan ?? string.Empty).Trim().ToUpperInvariant();
            if (value == "INICIO" || value == "START" || value == "BASIC" || value == "1")
            {
                normalizedPlan = "INICIO";
                normalizedCount = 1;
            }
            else if (value == "COMPLETO" || value == "COMPLETE" || value == "COMPLETA" || value == "3")
            {
                normalizedPlan = "COMPLETO";
                normalizedCount = 3;
            }
            else if (string.IsNullOrWhiteSpace(value) && documentCount.HasValue)
            {
                if (documentCount.Value == 1) { normalizedPlan = "INICIO"; normalizedCount = 1; }
                else if (documentCount.Value == 3) { normalizedPlan = "COMPLETO"; normalizedCount = 3; }
                else return false;
            }
            else
            {
                return false;
            }

            return !documentCount.HasValue || documentCount.Value == normalizedCount;
        }

        private static string NormalizePresupuestoCountry(string country)
        {
            var value = (country ?? string.Empty).Trim().ToUpperInvariant();
            switch (value)
            {
                case "BR": case "BRAZIL": case "BRASIL": return "BR";
                case "CL": case "CHILE": return "CL";
                case "CO": case "COLOMBIA": return "CO";
                case "PE": case "PERU": case "PERÚ": return "PE";
                case "UY": case "URUGUAY": return "UY";
                case "AR": case "ARGENTINA": return "AR";
                case "BO": case "BOLIVIA": return "BO";
                case "EC": case "ECUADOR": return "EC";
                case "GY": case "GUYANA": return "GY";
                case "PY": case "PARAGUAY": return "PY";
                case "SR": case "SURINAME": return "SR";
                case "VE": case "VENEZUELA": return "VE";
                default: return string.Empty;
            }
        }

        private static string MetadataValue(PaymentIntent intent, string key)
        {
            string value;
            return intent != null && intent.Metadata != null
                && intent.Metadata.TryGetValue(key, out value) && value != null
                ? value : string.Empty;
        }

        private static string TruncateMetadata(string value)
        {
            var trimmed = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
            return trimmed.Length > 500 ? trimmed.Substring(0, 500) : trimmed;
        }

        private string TryGetCurrencysymbols(string ISOCurrencySymbol)
        {
            var symbol = CultureInfo
            .GetCultures(CultureTypes.AllCultures)
            .Where(c => !c.IsNeutralCulture)
            .Select(culture => {
                try
                {
                    return new RegionInfo(culture.Name);
                }
                catch
                {
                    return null;
                }
            })
            .Where(ri => ri != null && ri.ISOCurrencySymbol == ISOCurrencySymbol)
            .Select(ri => ri.CurrencySymbol)
            .FirstOrDefault();
            return symbol;
        }
    }
}