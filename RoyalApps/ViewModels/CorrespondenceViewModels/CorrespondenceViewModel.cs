using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.CorrespondenceViewModel
{

    public class CorrespondenceViewModel
    {
        public CorrespondenceViewModel(ICorrespondenceRepository correspondenceRepository)
        {

        }
        public IList<Email> CorrespondenceEmail { get; set; }
        public IList<Email> CorrespondenceSms { get; set; }
        public IList<Email> CorrespondenceList { get; set; }
        public IList<Email> CorrespondenceInformation { get; set; }
        public Email CorrespondenceEmailDetails { get; set; }
        public PagedList.IPagedList<Xrm.Email> EmailList { get; set; }   
    }
}