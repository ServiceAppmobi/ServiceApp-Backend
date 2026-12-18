using System;

namespace RoyalApps.Areas.api.Models.PaymentModel
{
    /// <summary>
    /// Request to begin a paid service promotion broadcast to the nearest potential clients
    /// </summary>
    public class SendServicePromotionRequest
    {
        public Guid ServiceId { get; set; }
        public string Description { get; set; }
        public double RadiusKilometers { get; set; }
        public int? MaxRecipients { get; set; }

        // Optional payer details used only by the Brazil PIX checkout.
        public string PayerName { get; set; }
        public string PayerEmail { get; set; }
        public string TaxId { get; set; }

        public static string IsValid(SendServicePromotionRequest request)
        {
            if (request == null)
                return "A promotion request is required.";
            if (request.ServiceId == Guid.Empty)
                return "ServiceId is required.";
            if (string.IsNullOrWhiteSpace(request.Description))
                return "Description is required.";
            if (request.Description.Length > 1000)
                return "Description is too long.";
            if (request.RadiusKilometers <= 0)
                return "RadiusKilometers must be greater than zero.";
            if (request.MaxRecipients.HasValue && request.MaxRecipients.Value <= 0)
                return "MaxRecipients must be greater than zero.";
            return string.Empty;
        }
    }
}
