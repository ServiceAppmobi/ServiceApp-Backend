using System;
using System.Collections.Generic;
using System.Text;
using FluentNHibernate.Mapping;
using RoyalApps.Model;

namespace RoyalApps.Maps
{
    public class AspnetsectionsMap : ClassMap<Aspnetsections>
    {
        public AspnetsectionsMap()
        {
            Table("AspNetSections");
            LazyLoad();
            Id(x => x.sectionid).GeneratedBy.Identity().Column("SectionId");
            Map(x => x.sectioncontroller).Column("SectionController").Not.Nullable();
            Map(x => x.sectionaction).Column("SectionAction").Not.Nullable();
            Map(x => x.sectionstatus).Column("SectionStatus").Not.Nullable();
            Map(x => x.sectionaccessforall).Column("SectionAccessForAll");
        }
    }

}
