namespace RoyalApps.Areas.api.Models.NotificationsModel
{
    /// <summary>
    /// PushActionType
    /// </summary>
    public enum PushActionType
    {

        /// <summary>
        /// None action
        /// </summary>
        None = 0,

        /// <summary>
        /// Provider
        /// </summary>
        ProviderServicePending = 1,
        
        /// <summary>
        /// Client serice accepted
        /// </summary>
        ClientServiceAccepted = 2,

        /// <summary>
        /// Provider service closed
        /// </summary>
        ProviderServiceClosed = 3,

        /// <summary>
        /// Provider service closed
        /// </summary>
        ProviderServiceRating = 4,

        /// <summary>
        /// Provider promoted a service to nearby potential clients
        /// </summary>
        ServicePromotion = 5
    }
}