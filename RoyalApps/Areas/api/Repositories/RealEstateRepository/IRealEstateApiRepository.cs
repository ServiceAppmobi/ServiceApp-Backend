using DotNet.Highcharts;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Ninject.Activation;
using RoyalApps.Data.ModelMaps;
using RoyalApps.Data.SqlServer.Mapping;
using RoyalApps.Helpers;
using RoyalApps.Model;
using RoyalApps.Models;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Xrm;

namespace RoyalApps.Areas.API.Repostories
{
    public interface IRealEstateApiRepository
    {
        IList<new_lokal> GetLocals(Guid userCrmId, bool IsUserAdmin);
        IList<new_piwnica> GetBasements(Guid userCrmId, bool IsUserAdmin, Guid communityId);
        IList<new_garaz> GetGarages(Guid userCrmId, bool IsUserAdmin, Guid communityId);
        IList<new_miejsceparkingowe> GetParkings(Guid userCrmId, bool IsUserAdmin, Guid communityId);
    }
}
