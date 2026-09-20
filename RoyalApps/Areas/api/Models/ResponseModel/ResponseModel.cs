using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Models.ResponseModel
{
    public class ResponseModel
    {
        public string status { get; set; }
        public string code { get; set; }
        public string message { get; set; }
        public object data { get; set; }
    }
}