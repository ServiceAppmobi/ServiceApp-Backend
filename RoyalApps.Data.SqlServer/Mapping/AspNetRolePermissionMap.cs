using System;
using System.Collections.Generic;
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;

namespace RoyalApps.Maps
{
    public class AspnetrolepermissionMap : ClassMap<Aspnetrolepermission>
    {
        public AspnetrolepermissionMap()
        {
            Table("AspNetRolePermission");
            LazyLoad();
            Id(x => x.rolepermissionid).GeneratedBy.Identity().Column("RolePermissionId");
            References(x => x.aspnetroles).Column("RolePermissionRoleId");
            References(x => x.aspnetsections).Column("RolePermissionSectionId");
            Map(x => x.rolepermissionstatus).Column("RolePermissionStatus");
        }
    }
}
