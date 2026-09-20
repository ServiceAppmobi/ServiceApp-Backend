using RoyalApps.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xrm;

namespace RoyalApps.Repostories
{
    public interface IRealEstatesRepository
    {
        IList<Contact> AccountInformation(string loggedUserId);
        IList<new_piwnica> Basements(SessionContainer sessionContainer);
        IList<new_lokal> Locals(SessionContainer sessionContainer);
        IList<new_garaz> Garages(SessionContainer sessionContainer);
        IList<new_miejsceparkingowe> Parking(SessionContainer sessionContainer);
    }
}