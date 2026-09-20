using System;
using System.Text;
using System.Collections.Generic;

namespace RoyalApps.Model
{
    public class Aspnetsections
    {
        public virtual int sectionid { get; set; }
        public virtual string sectioncontroller { get; set; }
        public virtual string sectionaction { get; set; }
        public virtual string sectionstatus { get; set; }
        public virtual byte? sectionaccessforall { get; set; }
    }
}