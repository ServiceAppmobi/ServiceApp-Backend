using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.API.Models
{
    public class LocalModel
    {
        public string name { get; set; }
        public string type { get; set; }
        public string building { get; set; }
        public string street { get; set; }
        public decimal? area { get; set; }
        public double participation { get; set; }
        public string owner { get; set; }
        public string status { get; set; }
    }

    public class BasementModel
    {
        public string name { get; set; }
        public string building { get; set; }
        public string street { get; set; }
        public decimal? area { get; set; }
        public double participation { get; set; }
        public string owner { get; set; }
        public string status { get; set; }
    }

    public class GarageModel
    {
        public string name { get; set; }
        public string street { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public decimal? area { get; set; }
        public string owner { get; set; }
        public string status { get; set; }
    }

    public class ParkingModel
    {
        public string name { get; set; }
        public string street { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
        public decimal? area { get; set; }
        public string owner { get; set; }
        public string status { get; set; }
    }

    public class RealEstateResponseMessage<X, Y>
    {
        public string status { get; set; }
        public X messages { get; set; }
        public List<Y> data { get; set; }
    }
}