using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Helpers
{
    public class ChartModel<T>
    {
        public DateTime YearMonth { get; set; }
        public T Data { get; set; }
        public string YearMonthName { get; set; }
    }
}