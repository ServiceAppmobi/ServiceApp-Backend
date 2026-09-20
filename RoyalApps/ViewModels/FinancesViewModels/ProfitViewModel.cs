using Microsoft.Xrm.Sdk.Metadata;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.FinancesViewModels
{
    public class ProfitViewModel
    {
        public Guid Id { get; set; }

        public new_przychod Profit { get; set; }
        public OptionMetadataCollection OptionsAccountsType { get; set; }
        public OptionMetadataCollection OptionsStatus { get; set; }
        public OptionMetadataCollection OptionsCause { get; set; }
        public IList<Account> Communities { get; set; }
    }
}