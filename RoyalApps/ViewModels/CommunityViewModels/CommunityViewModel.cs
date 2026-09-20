using PagedList;
using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Xrm;

namespace RoyalApps.ViewModels.CommunityViewModels
{

    public class CommunityViewModel
    {
        public CommunityViewModel(ICommunityRepostiory communityRepository)
        {
            try
            {
            }
            catch (Exception Ex)
            {

                throw new HttpException(Ex.Message);
            }

        }

        public IList<Account> AccountList { get; set; }
        public PagedList.IPagedList<Contact> ContactList { get; set; }
        public new_ksiegowy Aaccountant { get; set; }
        public IList<Contact> MembersOfABoard { get; set; }
        public Account Acount { get; set; }
    }
}