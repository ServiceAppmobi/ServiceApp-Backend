using System;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    /// <summary>
    /// Base class for aplication CRM user
    /// </summary>
    public class CrmUserBase
    {
        /// <summary>
        /// CRM user identifier
        /// </summary>
        public Guid UserId { get; set; }
    }
}