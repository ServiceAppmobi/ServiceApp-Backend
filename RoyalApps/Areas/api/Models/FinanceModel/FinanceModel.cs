using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.API.Models
{
    /// <summary>
    /// Rent balance model
    /// </summary>
    public class RentBalance
    {
        /// <summary>
        /// Balance
        /// </summary>
        public string Balance { get; set; }

        /// <summary>
        /// Apartment balance amount (numeric, for mobile Finances)
        /// </summary>
        public decimal BalanceAmount { get; set; }
        public string Currency { get; set; }
        // Additive: country the apartment/property is in and its
        // currency symbol (Currency is that country's currency).
        public string Country { get; set; }
        public string CountryCode { get; set; }
        public string CurrencySymbol { get; set; }
        public string ApartmentId { get; set; }
        public string ApartmentName { get; set; }

        /// <summary>
        /// Last rent header
        /// </summary>
        public RentHeader LastRent { get; set; }
    }

    /// <summary>
    /// Rent payment header
    /// </summary>
    public class RentHeader
    {
        public string Amount { get; set; }
        public DateTime? CreateDate { get; set; }
        public DateTime? PaymentDate { get; set; }
    }

    public class RentModel
    {
        public Decimal? amount { get; set; }
        public DateTime? createDate { get; set; }
        public string status { get; set; }
        public int paymentDays { get; set; }
        public string currency { get; set; }
        public DateTime? paymentDate { get; set; }
        public DateTime? issuedDate { get; set; }
        public DateTime? dueDate { get; set; }
    }


    public class RentPaidModel
    {
        public Decimal? amount { get; set; }
        public DateTime? createDate { get; set; }
        public string paymentType { get; set; }
        public string name { get; set; }
        public string local { get; set; }
        public string currency { get; set; }
        public DateTime? date { get; set; }
        public string payerName { get; set; }
    }

    /// <summary>
    /// Advance payment (zaliczka czynszowa, CRM new_czynsz) for the
    /// logged user's apartment.
    /// </summary>
    public class AdvancePaymentModel
    {
        // Additive: CRM record id and raw status option value
        // (100000000 to pay, 100000001 unpaid, 100000002 overpaid,
        // 100000003 underpaid, 100000004 paid; null when unset).
        public string id { get; set; }
        public int? statusCode { get; set; }
        public decimal? amount { get; set; }
        public string currency { get; set; }
        public DateTime? paymentDate { get; set; }
        public DateTime? issuedDate { get; set; }
        // CRM stores only a payment-days option (new_terminplatnoci),
        // no due date, so dueDate is null and paymentDays carries it.
        public DateTime? dueDate { get; set; }
        public int paymentDays { get; set; }
        public string status { get; set; }
    }

    /// <summary>
    /// Payment (wplata zaliczki czynszowej, CRM
    /// new_wplatyzaliczkiczynszowej) for the logged user's apartment.
    /// </summary>
    public class ApartmentPaymentModel
    {
        public decimal? amount { get; set; }
        public string currency { get; set; }
        public DateTime? date { get; set; }
        public string payerName { get; set; }
        public string paymentType { get; set; }
    }

    /// <summary>
    /// Mobile Finances payload: apartment balance plus advance
    /// payments (Balance tab) and all apartment payments
    /// (Payments tab), scoped server-side to the logged user.
    /// </summary>
    public class FinancesModel
    {
        public string apartmentId { get; set; }
        public string apartmentName { get; set; }
        public decimal balanceAmount { get; set; }
        public string currency { get; set; }
        // Additive: country the apartment/property is in; currency
        // above is that country's currency (e.g. IE -> EUR, BR -> BRL).
        public string country { get; set; }
        public string countryCode { get; set; }
        public string currencySymbol { get; set; }
        public string balance { get; set; }
        public RentHeader lastRent { get; set; }
        public List<AdvancePaymentModel> advancePayments { get; set; }
        public List<ApartmentPaymentModel> payments { get; set; }
    }

    public class IncomeModel
    {
        public DateTime date { get; set; }
        public string name { get; set; }
        public string local { get; set; }
        public decimal? amount { get; set; }
        public string paymentType { get; set; }
        public string recipient { get; set; }
        public string owner { get; set; }
    }

    public class BillModel
    {
        public DateTime date { get; set; }
        public string name { get; set; }
        public string invoiceId { get; set; }
        public string status { get; set; }
        public string exhibitor { get; set; } 
        public decimal? amount { get; set; }
    }

    public class InvoiceModel
    {
        public DateTime date { get; set; }
        public string type { get; set; }
        public string invoiceId { get; set; }
        public string status { get; set; }
        public string client { get; set; }
        public decimal? amount { get; set; }
    }

    public class ProfitModel
    {
        public DateTime date { get; set; }
        public string name { get; set; }
        public decimal? amount { get; set; }
        public string type { get; set; }
        public string status { get; set; }
        public string exhibitor { get; set; }
        public string owner { get; set; }
    }

    public class FinanceResponseMessage<X, Y>
    {
        public string status { get; set; }
        public X messages { get; set; }
        public List<Y> data { get; set; }
    }
}