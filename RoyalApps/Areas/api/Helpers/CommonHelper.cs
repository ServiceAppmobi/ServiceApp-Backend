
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
            return GetConfiguredSecret(
                new[] { "Stripe_Webhook_Secret", "STRIPE_WEBHOOK_SECRET", "PromotionWebhookSigningSecretLive" });
        }

        // Receptionist and the core mobile API have separate Stripe webhook
        // endpoints. Stripe issues a different signing secret per endpoint;
        // never assume one endpoint's whsec value can validate the other.
        // Fall back to the legacy shared setting only for backwards
        // compatibility with existing deployments that intentionally share it.
        public static string GetReceptionistStripeWebhookSecret()
        {
            return GetConfiguredSecret(new[]
            {
                "Receptionist_Stripe_Webhook_Secret",
                "RECEPTIONIST_STRIPE_WEBHOOK_SECRET",
                "Stripe_Webhook_Secret",
                "STRIPE_WEBHOOK_SECRET"
            });
        }

        private static string GetConfiguredSecret(string[] names)
        {
            foreach (var name in names)
            {
                var configured = ConfigurationManager.AppSettings[name];
                if (!IsPlaceholder(configured)) return configured.Trim();

                var environment = Environment.GetEnvironmentVariable(name);
                if (!IsPlaceholder(environment)) return environment.Trim();
            }
            return string.Empty;
        }

    }  
}