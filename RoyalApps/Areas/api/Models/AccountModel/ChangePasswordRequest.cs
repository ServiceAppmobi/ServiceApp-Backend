using RoyalApps.Areas.api.Consts;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    /// <summary>
    /// Change password request
    /// </summary>
    public class ChangePasswordRequest
    {
        /// <summary>
        /// Current password
        /// </summary>
        public string CurrentPassword { get; set; }


        /// <summary>
        /// New password
        /// </summary>
        public string NewPassword { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(ChangePasswordRequest model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.NewPassword))
            {
                return CommonConsts.E080;
            }

            if (model.NewPassword.Length < 6)
            {
                return CommonConsts.E081;
            }

            if (model.NewPassword.Length > 30)
            {
                return CommonConsts.E082;
            }

            return string.Empty;
        }
    }
}