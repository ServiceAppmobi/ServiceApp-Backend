using Microsoft.Xrm.Sdk.Metadata;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.FinancesViewModels
{
    /* BillPopUp.cshtml */
    public class BillsViewModel
    {
        public Guid Id { get; set; }

        public OptionMetadataCollection OptionsRodzajRachunku { get; set; }
        public OptionMetadataCollection OptionsStatus { get; set; }
        public OptionMetadataCollection OptionsPrzeznaczenie { get; set; }
        public List<new_firma> Issuers { get; set; }

        public new_fakturawprowadzanie Bill { get; set; }
    }
}