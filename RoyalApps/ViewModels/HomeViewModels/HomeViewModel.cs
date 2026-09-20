using DotNet.Highcharts;
using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.HomeViewModels
{

    public class HomeViewModel
    {
        public HomeViewModel(IHomeRepository homeRepository)
        {
        
        }

        public decimal? CheckBalance { get; set; }
        public bool CheckIfChangedPassword { get; set; }
        public IList<Account> AccountCommunityInformations { get; set; }
        public IList<Contact> AccountInformations { get; set; }
        public new_zarzadca Administrator { get; set; }
        public bool CommunityStatus { get; set; }
        public IList<new_odczytlicznika> CountersResults { get; set; }
        public IList<new_licznikgazu> Counters { get; set; }
        public new_licznikgazu CounterDetails { get; set; }
        public Highcharts CounterResultDiagram { get; set; }
        public new_zarzadca ServiceCompanies { get; set; }
        public new_zarzadca Calendar { get; set; }

        public PagedList.IPagedList<Xrm.new_odczytlicznika> CounterResultsList { get; set; }

    }
}