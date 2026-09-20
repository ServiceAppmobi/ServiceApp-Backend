using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.DocumentsViewModel
{

    public class AddsViewModel
    {
        public IList<Account> Community { get; set; }
        public new_ogoszenia AdDetails { get; set; }
    }
}