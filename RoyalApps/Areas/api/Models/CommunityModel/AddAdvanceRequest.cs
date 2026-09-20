using RoyalApps.Areas.api.Consts;
using System;

namespace RoyalApps.Areas.api.Models.CommunityModel
{
    public class AddAdvanceRequest
    {
        public string ApartmentId { get; set; }
        public decimal? Amount { get; set; }
        public string Note { get; set; }

        public string IsValid()
        {
            if (String.IsNullOrEmpty(ApartmentId))
                return CommonConsts.E502;

            if (Amount == null)
                return CommonConsts.E502;

            if (String.IsNullOrEmpty(Note))
                return CommonConsts.E502;

            return String.Empty;
        }
    }
}