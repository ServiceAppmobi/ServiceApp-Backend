using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.AccountModel
{
    public class ServiceEnabledResponse
    {
        public object Value { get; set; }
        public string Price { get; set; }
        public string Currency { get; set; }
    }
}