using RoyalApps.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xrm;

namespace RoyalApps.Repostories
{
    public interface ICommunityRepostiory
    {
        IList<Account> CommunityHousing(SessionContainer sessionContainer);
        IList<Contact> CommunityContacts(Guid communityId);
        new_ksiegowy Aaccountant(SessionContainer sessionContainer);
        IList<Contact> MembersOfABoard(SessionContainer sessionContainer);
        bool AddNewCommunity(Account account);
        bool AddNewLead(Lead lead);
        IList<Account> GetCommunity(SessionContainer sessionContainer);
        bool AccountShareUpdate(int[] checkbox, SessionContainer sessionContainer);
    }
}
