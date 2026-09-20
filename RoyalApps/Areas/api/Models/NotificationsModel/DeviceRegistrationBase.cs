using RoyalApps.Areas.api.Consts;

namespace RoyalApps.Areas.api.Models.NotificationsModel
{
    /// <summary>
    /// DeviceRegistrationBase
    /// </summary>
    public class DeviceRegistrationBase
    {
        /// <summary>
        /// Unique device identifier
        /// </summary>
        public string DeviceId { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(DeviceRegistrationBase model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrWhiteSpace(model.DeviceId))
            {
                return CommonConsts.E276;
            }

            return null;
        }
    }
}