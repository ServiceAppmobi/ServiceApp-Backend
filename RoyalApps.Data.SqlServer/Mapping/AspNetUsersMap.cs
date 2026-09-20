using System; 
using System.Collections.Generic; 
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;

namespace RoyalApps.Maps
{
    public class AspnetusersMap : ClassMap<Aspnetusers> {
        
        public AspnetusersMap() {
            Table("AspNetUsers");
            LazyLoad();
            Id(x => x.id).GeneratedBy.Assigned().Column("Id");
            Map(x => x.username).Column("UserName");
            Map(x => x.passwordhash).Column("PasswordHash");
            Map(x => x.securitystamp).Column("SecurityStamp");
            Map(x => x.discriminator).Column("Discriminator").Not.Nullable();
            HasMany(x => x.aspnetuserclaims).KeyColumn("User_Id");
            HasMany(x => x.aspnetuserdetails).KeyColumn("UserId");
            HasMany(x => x.aspnetuserlogins).KeyColumn("UserId");
            HasMany(x => x.aspnetuserroles).KeyColumn("UserId");
        }
    }
}
