using Microsoft.Xrm.Sdk.Metadata;
using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.ReportsViewModel
{

    public class FailuresViewModel
    {
        public Incident Failure { get; set; }
        public IList<Account> Community { get; set; }
        public OptionMetadataCollection PriorityStatus { get; set; }
        public OptionMetadataCollection StatusCode { get; set; }
    }
}