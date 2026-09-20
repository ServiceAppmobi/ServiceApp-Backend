using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Models
{
    /// <summary>
    /// Store Transaction detail in this object
    /// </summary>
    public class Transaction
    {
        /// <summary>
        /// this is TransactionId 
        /// </summary>
        public string id { get; set; }
        public List<object> addOns { get; set; }
        public int amount { get; set; }
        public object avsErrorResponseCode { get; set; }
        public string avsPostalCodeResponseCode { get; set; }
        public string avsStreetAddressResponseCode { get; set; }
        public BillingAddress billingAddress { get; set; }
        public object channel { get; set; }
        public DateTime createdAt { get; set; }
        public CreditCard creditCard { get; set; }
        public string currencyIsoCode { get; set; }
        public CustomerDetails customerDetails { get; set; }
        public string cvvResponseCode { get; set; }
        public Descriptor descriptor { get; set; }
        public List<object> discounts { get; set; }
        public List<object> disputes { get; set; }
        public GatewayRejectionReason gatewayRejectionReason { get; set; }
        public string merchantAccountId { get; set; }
        public object orderId { get; set; }
        public object planId { get; set; }
        public string processorAuthorizationCode { get; set; }
        public string processorResponseCode { get; set; }
        public string processorResponseText { get; set; }
        public object processorSettlementResponseCode { get; set; }
        public object processorSettlementResponseText { get; set; }
        public object additionalProcessorResponse { get; set; }
        public object voiceReferralNumber { get; set; }
        public object purchaseOrderNumber { get; set; }
        public bool recurring { get; set; }
        public object refundedTransactionId { get; set; }
        public List<object> refundIds { get; set; }
        public List<object> partialSettlementTransactionIds { get; set; }
        public object authorizedTransactionId { get; set; }
        public string settlementBatchId { get; set; }
        public ShippingAddress shippingAddress { get; set; }
        public EscrowStatus escrowStatus { get; set; }
        public Status status { get; set; }
        public List<StatusHistory> statusHistory { get; set; }
        public List<object> authorizationAdjustments { get; set; }
        public object subscriptionId { get; set; }
        public SubscriptionDetails subscriptionDetails { get; set; }
        public object taxAmount { get; set; }
        public bool taxExempt { get; set; }
        public Type type { get; set; }
        public DateTime updatedAt { get; set; }
        public CustomFields customFields { get; set; }
        public object serviceFeeAmount { get; set; }
        public DisbursementDetails disbursementDetails { get; set; }
        public object applePayDetails { get; set; }
        public object androidPayDetails { get; set; }
        public object amexExpressCheckoutDetails { get; set; }
        public object payPalDetails { get; set; }
        public object coinbaseDetails { get; set; }
        public object venmoAccountDetails { get; set; }
        public object usBankAccountDetails { get; set; }
        public object idealPaymentDetails { get; set; }
        public object visaCheckoutCardDetails { get; set; }
        public object masterpassCardDetails { get; set; }
        public PaymentInstrumentType paymentInstrumentType { get; set; }
        public object riskData { get; set; }
        public object threeDSecureInfo { get; set; }
        public object facilitatedDetails { get; set; }
        public object facilitatorDetails { get; set; }
        public object discountAmount { get; set; }
        public object shippingAmount { get; set; }
        public object shipsFromPostalCode { get; set; }
    }
    public class BillingAddress
    {
        public string id { get; set; }
        public object customerId { get; set; }
        public string firstName { get; set; }
        public string lastName { get; set; }
        public string company { get; set; }
        public string streetAddress { get; set; }
        public string extendedAddress { get; set; }
        public string locality { get; set; }
        public string region { get; set; }
        public string postalCode { get; set; }
        public string countryCodeAlpha2 { get; set; }
        public string countryCodeAlpha3 { get; set; }
        public string countryCodeNumeric { get; set; }
        public string countryName { get; set; }
        public object createdAt { get; set; }
        public object updatedAt { get; set; }
    }

    public class CardType
    {
    }

    public class CustomerLocation
    {
    }

    public class BillingAddress2
    {
        public object id { get; set; }
        public object customerId { get; set; }
        public object firstName { get; set; }
        public object lastName { get; set; }
        public object company { get; set; }
        public object streetAddress { get; set; }
        public object extendedAddress { get; set; }
        public object locality { get; set; }
        public object region { get; set; }
        public object postalCode { get; set; }
        public object countryCodeAlpha2 { get; set; }
        public object countryCodeAlpha3 { get; set; }
        public object countryCodeNumeric { get; set; }
        public object countryName { get; set; }
        public object createdAt { get; set; }
        public object updatedAt { get; set; }
    }

    public class Prepaid
    {
    }

    public class Payroll
    {
    }

    public class Debit
    {
    }

    public class Commercial
    {
    }

    public class Healthcare
    {
    }

    public class DurbinRegulated
    {
    }

    public class CreditCard
    {
        public string bin { get; set; }
        public string cardholderName { get; set; }
        public CardType cardType { get; set; }
        public object createdAt { get; set; }
        public object customerId { get; set; }
        public object isDefault { get; set; }
        public bool isVenmoSdk { get; set; }
        public object isExpired { get; set; }
        public CustomerLocation customerLocation { get; set; }
        public string lastFour { get; set; }
        public string uniqueNumberIdentifier { get; set; }
        public List<object> subscriptions { get; set; }
        public string token { get; set; }
        public object updatedAt { get; set; }
        public BillingAddress2 billingAddress { get; set; }
        public string expirationMonth { get; set; }
        public string expirationYear { get; set; }
        public Prepaid prepaid { get; set; }
        public Payroll payroll { get; set; }
        public Debit debit { get; set; }
        public Commercial commercial { get; set; }
        public Healthcare healthcare { get; set; }
        public DurbinRegulated durbinRegulated { get; set; }
        public string imageUrl { get; set; }
        public object verification { get; set; }
        public string countryOfIssuance { get; set; }
        public string issuingBank { get; set; }
        public string productId { get; set; }
        public string expirationDate { get; set; }
        public string maskedNumber { get; set; }
    }

    public class CustomerDetails
    {
        public string id { get; set; }
        public string firstName { get; set; }
        public string lastName { get; set; }
        public string company { get; set; }
        public string email { get; set; }
        public string phone { get; set; }
        public object fax { get; set; }
        public object website { get; set; }
    }

    public class Descriptor
    {
        public object name { get; set; }
        public object phone { get; set; }
        public object url { get; set; }
    }

    public class GatewayRejectionReason
    {
    }

    public class ShippingAddress
    {
        public object id { get; set; }
        public object customerId { get; set; }
        public object firstName { get; set; }
        public object lastName { get; set; }
        public object company { get; set; }
        public object streetAddress { get; set; }
        public object extendedAddress { get; set; }
        public object locality { get; set; }
        public object region { get; set; }
        public object postalCode { get; set; }
        public object countryCodeAlpha2 { get; set; }
        public object countryCodeAlpha3 { get; set; }
        public object countryCodeNumeric { get; set; }
        public object countryName { get; set; }
        public object createdAt { get; set; }
        public object updatedAt { get; set; }
    }

    public class EscrowStatus
    {
    }

    public class Status
    {
    }

    public class Status2
    {
    }

    public class Source
    {
    }

    public class StatusHistory
    {
        public int amount { get; set; }
        public Status2 status { get; set; }
        public DateTime timestamp { get; set; }
        public Source source { get; set; }
        public string user { get; set; }
    }

    public class SubscriptionDetails
    {
        public object billingPeriodEndDate { get; set; }
        public object billingPeriodStartDate { get; set; }
    }

    public class Type
    {
    }

    public class CustomFields
    {
    }

    public class DisbursementDetails
    {
        public int settlementAmount { get; set; }
        public string settlementCurrencyIsoCode { get; set; }
        public string settlementCurrencyExchangeRate { get; set; }
        public bool fundsHeld { get; set; }
        public bool success { get; set; }
        public DateTime disbursementDate { get; set; }
    }

    public class PaymentInstrumentType
    {
    }

   
}

