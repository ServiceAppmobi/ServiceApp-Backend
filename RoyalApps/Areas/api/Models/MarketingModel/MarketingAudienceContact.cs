using System;

namespace RoyalApps.Areas.api.Models.MarketingModel
{
    public class MarketingAudienceContact
    {
        public string contact_id { get; set; }
        public string phone { get; set; }
        public string phone_country_code { get; set; }
        public string first_name { get; set; }
        public string role { get; set; }
        public string country { get; set; }
        public string city { get; set; }
        public bool app_installed { get; set; }
        public bool app_registered { get; set; }
    }
}
