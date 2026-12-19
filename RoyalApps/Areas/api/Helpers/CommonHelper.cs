
using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using NLog;
using RoyalApps.Areas.api.Consts;
using RoyalApps.Helpers;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;

namespace RoyalApps.Areas.api.Helpers
{
    public class CommonHelper
    {
        /// <summary>
        /// Pobranie średniej oceny ze zleceń
        /// </summary>
        /// <param name="ratings">lista ocen</param>
        /// <returns>int</returns>
        public static int GetAverageService(List<int> ratings)
        {
            if (!ratings.Any())
                return 0;
            try
            {
                int average = 0;
                foreach (var rating in ratings)
                {
                    average += Convert.ToInt32(MapHelper.GetRatingValue(rating));
                }

                return average / ratings.Count;
            }
            catch (Exception)
            {

                throw;
            }
        }


        // The live server config may carry the Stripe secret under
        // Stripe_Secret_Key (merged from a previous deployment) while
        // Web.config names it Stripe_Account and can ship a REPLACE_ON_SERVER
        // placeholder. Accept every known name and ignore placeholders,
        // mirroring ReceptionistController.GetStripeKey, otherwise Stripe
        // calls fail with an empty/placeholder API key.
        public static string GetStripeKey()
        {
            string[] names =
            {
                "Stripe_Account", "Stripe_Secret_Key", "StripeSecretKey",
                "STRIPE_SECRET_KEY", "Stripe_Api_Key"
            };
            foreach (var name in names)
            {
                var value = ConfigurationManager.AppSettings[name]
                    ?? Environment.GetEnvironmentVariable(name);
                if (!IsPlaceholder(value))
                    return value.Trim();
            }
            return string.Empty;
        }

        // Optional publishable key for the mobile PaymentSheet. Returns an
        // empty string when not configured (apps fall back to their bundled
        // key). Only pk_ values are returned so a misconfigured secret key
        // can never be sent to a client.
        public static string GetStripePublishableKey()
        {
            string[] names =
            {
                "Stripe_Publishable_Key", "StripePublishableKey",
                "STRIPE_PUBLISHABLE_KEY", "Stripe_PublishableKey",
                "Stripe_Public_Key"
            };
            foreach (var name in names)
            {
                var value = ConfigurationManager.AppSettings[name]
                    ?? Environment.GetEnvironmentVariable(name);
                if (!IsPlaceholder(value) && value.Trim().StartsWith("pk_", StringComparison.Ordinal))
                    return value.Trim();
            }
            return string.Empty;
        }

        private static bool IsPlaceholder(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                || value.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0
                || value.Trim().StartsWith("__", StringComparison.Ordinal);
        }


        public static string GetStripeWebhookSecret()
        {
            var secret = ConfigurationManager.AppSettings["Stripe_Webhook_Secret"];
            if (string.IsNullOrWhiteSpace(secret) || secret.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0 || secret.Trim().StartsWith("__", StringComparison.Ordinal))
                secret = Environment.GetEnvironmentVariable("Stripe_Webhook_Secret");
            if (string.IsNullOrWhiteSpace(secret) || secret.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0 || secret.Trim().StartsWith("__", StringComparison.Ordinal))
                secret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET");
            if (string.IsNullOrWhiteSpace(secret) || secret.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0 || secret.Trim().StartsWith("__", StringComparison.Ordinal))
                secret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SIGNING_SECRET");
            // Existing production alias used by the live promotion webhook.
            if (string.IsNullOrWhiteSpace(secret) || secret.IndexOf("REPLACE_ON_SERVER", StringComparison.OrdinalIgnoreCase) >= 0 || secret.Trim().StartsWith("__", StringComparison.Ordinal))
                secret = Environment.GetEnvironmentVariable("PromotionWebhookSigningSecretLive");
            return string.IsNullOrWhiteSpace(secret) ? null : secret.Trim();
        }

    }  
}