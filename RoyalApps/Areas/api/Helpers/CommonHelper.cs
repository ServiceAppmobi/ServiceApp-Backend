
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


        public static string GetStripeKey() => ConfigurationManager.AppSettings["Stripe_Account"];


        public static string GetStripeWebhookSecret()
        {            
            return ConfigurationManager.AppSettings["Stripe_Webhook_Secret"];
        }

    }  
}