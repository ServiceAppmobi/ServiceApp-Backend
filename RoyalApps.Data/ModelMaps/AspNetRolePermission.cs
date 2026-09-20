using System;
using System.Text;
using System.Collections.Generic;

namespace RoyalApps.Model
{
    public class Aspnetrolepermission
    {
        public virtual int rolepermissionid { get; set; }
        public virtual Aspnetroles aspnetroles { get; set; }
        public virtual Aspnetsections aspnetsections { get; set; }
        public virtual byte? rolepermissionstatus { get; set; }
    }
}