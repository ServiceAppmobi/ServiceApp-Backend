using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.API.Models
{
    public class CounterModel
    {
        public string type { get; set; }
        public DateTime? createdOn { get; set; }
        public Decimal? resultReading { get; set; }
        public Decimal? wear { get; set; }
        public string nr { get; set; }
    }

    public class CounterResponseMessage
    {
        public string status { get; set; }
        public List<string> messages { get; set; }
        public List<CounterModel> data { get; set; }
    }
     
}