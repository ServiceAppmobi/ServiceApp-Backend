namespace RoyalApps.Areas.api.Models.OrderModel
{
    /// <summary>
    /// DeleteServiceRequest
    /// </summary>
    public class DeleteOrderRequest : OrderRequestBase
    {
        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(DeleteOrderRequest model)
        {
            return OrderRequestBase.IsValid((OrderRequestBase)model);
        }
    }
}