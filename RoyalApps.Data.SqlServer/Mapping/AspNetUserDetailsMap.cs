using System; 
using System.Collections.Generic; 
using System.Text; 
using FluentNHibernate.Mapping;
using RoyalApps.Model;


namespace RoyalApps.Maps {

    public class AspnetuserdetailsMap : ClassMap<Aspnetuserdetails>
    {

        public AspnetuserdetailsMap()
        {
            Table("AspNetUserDetails");
            LazyLoad();
            Id(x => x.userid).GeneratedBy.Assigned().Column("UserId");
            //References(x => x.aspnetusers).Column("UserId");
            Map(x => x.useridcrm).Column("UserIdCrm").Not.Nullable();
            Map(x => x.useremail).Column("UserEmail");
            Map(x => x.isEmailConfirmed).Column("IsEmailConfirmed");
            Map(x => x.userphone).Column("UserPhone");
            Map(x => x.usercommunityid).Column("UserCommunityId");
            Map(x => x.username).Column("UserName");
            Map(x => x.usersurname).Column("UserSurname");
            Map(x => x.userischangedpass).Column("UserIsChangedPass");
            Map(x => x.StripeSubscriptionId).Column("StripeSubscriptionId");
            Map(x => x.StripeCustomerId).Column("StripeCustomerId");
            Map(x => x.IsSubscriptionActive).Column("IsSubscriptionActive");            
        }
    }
}
