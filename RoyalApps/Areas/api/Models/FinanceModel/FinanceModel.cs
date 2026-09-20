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
    }


    public class RentPaidModel
    {
        public Decimal? amount { get; set; }
        public DateTime? createDate { get; set; }
        public string paymentType { get; set; }
        public string name { get; set; }
        public string local { get; set; }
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