using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.ReportsViewModel
{

    public class ReportsViewModel
    {
        public ReportsViewModel(IReportsRepository reportsRepository)
        {

        }
        public IList<Incident> Failures { get; set; }
        public IList<Incident> Faults { get; set; }
        public IList<Incident> Applies { get; set; }
        public Incident FailureDetails { get; set; }
        public PagedList.IPagedList<Xrm.Incident> IncidentList { get; set; }
    }
}