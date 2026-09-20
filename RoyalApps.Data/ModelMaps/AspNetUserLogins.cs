using System;
using System.Text;
using System.Collections.Generic;


namespace RoyalApps.Model
{

    public class Aspnetuserlogins
    {
        
        public virtual string loginprovider { get; set; }
        public virtual string providerkey { get; set; }
        public virtual string userid { get; set; }
        public virtual Aspnetusers aspnetusers { get; set; }
        #region NHibernate Composite Key Requirements
        public override bool Equals(object obj)
        {
            if (obj == null) return false;
            var t = obj as Aspnetuserlogins;
            if (t == null) return false;
            if (userid == t.userid
             && loginprovider == t.loginprovider
             && providerkey == t.providerkey)
                return true;

            return false;
        }
        public override int GetHashCode()
        {
            int hash = GetType().GetHashCode();
            hash = (hash * 397) ^ userid.GetHashCode();
            hash = (hash * 397) ^ loginprovider.GetHashCode();
            hash = (hash * 397) ^ providerkey.GetHashCode();

            return hash;
        }
        #endregion
    }
}
