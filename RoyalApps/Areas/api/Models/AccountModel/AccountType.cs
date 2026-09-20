namespace RoyalApps.Areas.api.Models.AccountModel
{
    /// <summary>
    /// CRM account type
    /// </summary>
    public enum AccountType
    {
        /// <summary>
        /// Application user - customer
        /// </summary>
        AppUser = 100000009,

        /// <summary>
        /// Service provider
        /// </summary>
        ServiceProvider = 100000006,

        /// <summary>
        /// Administrator
        /// </summary>
        PropertyManager = 100000000,

        Tenant = 100000004,

        Owner = 100000005,

        Accountant = 100000003,

        Inspector = 100000007,

        BoardMember = 100000011,

        DebtCollector = 100000012
    }
}