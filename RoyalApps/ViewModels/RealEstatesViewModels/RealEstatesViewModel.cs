using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.RealEstatesViewModels
{

    public class RealEstatesViewModel
    {
        public RealEstatesViewModel(IRealEstatesRepository realEstatesRepository)
        {

        }

        public IList<Contact> AccountInformation { get; set; }
        public IList<new_piwnica> Basements { get; set; }
        public IList<new_lokal> Locals { get; set; }
        public IList<new_garaz> Garages { get; set; }
        public IList<new_miejsceparkingowe> Parking { get; set; }

        public PagedList.IPagedList<Xrm.new_lokal> ListLokal { get; set; }
        public PagedList.IPagedList<Xrm.new_piwnica> ListPiwnica { get; set; }
        public PagedList.IPagedList<Xrm.new_garaz> ListGaraz { get; set; }
        public PagedList.IPagedList<Xrm.new_miejsceparkingowe> ListParking { get; set; }
     
    }
}