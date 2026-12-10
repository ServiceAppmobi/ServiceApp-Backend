using System;
using System.Collections.Generic;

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
        public string device_platform { get; set; }
        public List<string> device_platforms { get; set; }
        public List<string> provided_services { get; set; }
        public List<string> provided_service_ids { get; set; }
    }
    public class MarketingCrmRecord
    {
        public string entity_name { get; set; }
        public string record_id { get; set; }
        public string phone { get; set; }
        public string first_name { get; set; }
        public string last_name { get; set; }
        public string email { get; set; }
        public string country { get; set; }
        public string city { get; set; }
        public string device_platform { get; set; }
        public List<string> device_platforms { get; set; }
        public List<string> provided_services { get; set; }
        public List<string> provided_service_ids { get; set; }
        public bool app_registered { get; set; }
    }
}
