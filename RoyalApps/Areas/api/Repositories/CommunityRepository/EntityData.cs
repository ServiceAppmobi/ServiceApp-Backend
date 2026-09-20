using RoyalApps.Areas.api.Consts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Repositories.CommunityRepository
{
    public class EntityData
    {
        public string Id { get; set; }
        public string Name { get; set; }

        public string IsValid()
        {
            if (string.IsNullOrEmpty(Id) && string.IsNullOrEmpty(Name))
                return CommonConsts.E521;

            if (string.IsNullOrEmpty(Id)) return string.Empty;
            return !Guid.TryParse(Id, out var idGuid) ? CommonConsts.E518 : string.Empty;
        }
    }
}