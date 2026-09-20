using System;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    /// <summary>
    /// Email
    /// </summary>
    public class EmailModel
    {
        /// <summary>
        /// Create date
        /// </summary>
        public DateTime? CreateAt { get; set;  }

        /// <summary>
        /// Email address from
        /// </summary>
        public string EmailFrom { get; set; }

        /// <summary>
        /// Email address to
        /// </summary>
        public string EmailTo { get; set; }

        /// <summary>
        /// Topic
        /// </summary>
        public string Topic { get; set; }

        /// <summary>
        /// Message body in HTML
        /// </summary>
        public string MessageBody { get; set; }
    }
}