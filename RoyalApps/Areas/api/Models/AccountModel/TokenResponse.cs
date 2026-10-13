using Newtonsoft.Json;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    /// <summary>
    /// TokenResponse
    /// </summary>
    public class TokenResponse
    {
        /// <summary>
        /// Access_token
        /// </summary>
        public string Access_token { get; set; }

        /// <summary>
        /// Token_type
        /// </summary>
        public string Token_type { get; set; }

        /// <summary>
        /// Expires_in
        /// </summary>
        public string Expires_in { get; set; }

        /// <summary>
        /// UserName
        /// </summary>
        public string UserName { get; set; }

        /// <summary>
        /// AccountTypeId
        /// </summary>
        public string AccountTypeId { get; set; }

        /// <summary>
        /// issued
        /// </summary>
        [JsonProperty(PropertyName = ".issued")]
        public string Issued { get; set; }

        /// <summary>
        /// Eexpires
        /// </summary>
        [JsonProperty(PropertyName = ".expires")]
        public string Expires { get; set; }

        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string ProfileImage { get; set; }
        public string Locale { get; set; }
    }
}