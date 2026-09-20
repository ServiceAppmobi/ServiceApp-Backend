using System;
using System.Collections.Generic;
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;

namespace RoyalApps.Maps
{
    public class AspnetrolesMap : ClassMap<Aspnetroles>
    {

        public AspnetrolesMap()
        {
            Table("AspNetRoles");
            LazyLoad();
            Id(x => x.id).GeneratedBy.Assigned().Column("Id");
            Map(x => x.name).Column("Name").Not.Nullable();
            HasMany(x => x.aspnetuserroles).KeyColumn("RoleId");
        }
    }
}
