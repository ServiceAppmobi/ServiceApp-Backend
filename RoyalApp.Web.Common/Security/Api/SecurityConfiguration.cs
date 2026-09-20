using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoyalApps.Web.Common.Security.Api
{
    public class SecurityConfiguration
    {
        public const string AuthenticationScheme = "X-Token";
        public const string CertificateScheme = "WebAPI-Token";
        public const int ValidityPeriodInMinutes = 5;
    }
}
