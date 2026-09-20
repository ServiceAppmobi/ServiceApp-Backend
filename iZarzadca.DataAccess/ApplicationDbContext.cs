using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNet.Identity.EntityFramework;
using RoyalApps.Data.ModelMaps;
using RoyalApps.Model;

namespace iZarzadca.DataAccess
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {        
        public ApplicationDbContext() : base("DefaultConnection")
        {
     
        }
    }
}
