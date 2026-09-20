using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.API.Models
{
    public class ListParameterModel
    {
        public int? page { get; set; }
        public Guid selectedCommunityId { get; set; }
        public bool switchAdmin { get; set; }
    }
}