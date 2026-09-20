using RoyalApps.Areas.api.Consts;

namespace RoyalApps.Areas.api.Models.OrderModel
{
    /// <summary>
    /// OrderOpinionRequest
    /// </summary>
    public class OrderOpinionRequest : OrderRequestBase
    {
        /// <summary>
        /// Rating
        /// </summary>
        public int? Rating { get; set; }

        /// <summary>
        /// Opinion
        /// </summary>
        public string Opinion { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(OrderOpinionRequest model)
        {
            string error = OrderRequestBase.IsValid((OrderRequestBase)model);

            if (!string.IsNullOrWhiteSpace(error))
            {
                return error;
            }

            if (model.Rating == null)
            {
                return CommonConsts.E254;
            }

            if (model.Rating < 1 || model.Rating > 5)
            {
                return CommonConsts.E255;
            }

            if (model.Opinion == null)
            {
                return CommonConsts.E256;
            }

            return string.Empty;
        }
    }
}