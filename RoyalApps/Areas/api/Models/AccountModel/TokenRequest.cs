using RoyalApps.Areas.api.Consts;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    /// <summary>
    /// TokenRequest
    /// </summary>
    public class TokenRequest
    {
        /// <summary>
        /// UserName
        /// </summary>
        public string Email { get; set; }
        /// <summary>
        /// UserName
        /// </summary>
        public string UserName { get; set; }

        /// <summary>
        /// Password
        /// </summary>
        public string Password { get; set; }

        /// <summary>
        /// Check if model is valid 
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(TokenRequest model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrWhiteSpace(model.UserName) 
                && string.IsNullOrWhiteSpace(model.Email))
            {
                return CommonConsts.E274;
            }

            if (string.IsNullOrWhiteSpace(model.Password)
                || model.Password.Trim().Length == 0)
            {
                return CommonConsts.E275;
            }

            return string.Empty;
        }
    }
}