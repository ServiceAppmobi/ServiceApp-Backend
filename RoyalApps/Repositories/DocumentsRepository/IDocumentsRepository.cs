using RoyalApps.Models;
using RoyalApps.ViewModels.DocumentsViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xrm;

namespace RoyalApps.Repostories
{
    public interface IDocumentsRepository
    {
        IList<new_ogoszenia> Ads(SessionContainer sessionContainer);
        new_ogoszenia AdDetails(Guid id, SessionContainer sessionContainer);
        bool AdSave(AddsViewModel ad);
        bool AdEdit(AddsViewModel ad);
        void RegistrationShowAdToMD(SessionContainer sessionContainer, new_ogoszenia ads);
        void RegistrationPrintAdMD(SessionContainer sessionContainer, new_ogoszenia ads);
    }
}