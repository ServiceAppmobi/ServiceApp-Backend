namespace RoyalApps.Areas.api.Models.OrderModel
{
    /// <summary>
    /// Order accept cost
    /// </summary>
    public class OrderAcceptCost
    {
        /// <summary>
        /// Price
        /// </summary>
        public decimal Price { get; set; }

        /// <summary>
        /// Currency
        /// </summary>
        public string Currency { get; set; }
    }
}