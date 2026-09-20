namespace RoyalApps.Areas.api.Models.OrderModel
{
    /// <summary>
    /// CloseOrderRequest
    /// </summary>
    public class CloseOrderRequest : OrderRequestBase
    {
        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(CloseOrderRequest model)
        {
            return OrderRequestBase.IsValid((OrderRequestBase)model);
        }
    }
}