using DotNet.Highcharts;
using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using Xrm;

namespace RoyalApps.ViewModels.AccountViewModels
{

    public class AccountViewModel
    {
        public AccountViewModel(IHomeRepository homeRepository) 
        { 
            //nothing
        }

        public List<Object> Languages { get; set; }
        public string LanguageName { get; set; }

    }
}