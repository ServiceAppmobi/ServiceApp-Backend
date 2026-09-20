using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;

using RoyalApps.Web.Common.Helpers;

namespace RoyalApps.Web.Common.Security.Api
{
    public class Token
    {

        public Token(string userId, string applicationId, string timeSpan)
        {
            UserId = userId;
            ApplicationId = applicationId;
            TimeSpan = timeSpan;

        }

        public string UserId { get; private set; }
        public string ApplicationId { get; set; }
        public string TimeSpan { get; set; }

        public string Encrypt()
        {
            CryptographyHelper cryptographyHelper = new CryptographyHelper();
            X509Certificate2 certificate = cryptographyHelper.GetX509Certificate("CN=" + SecurityConfiguration.CertificateScheme);
            return cryptographyHelper.Encrypt(certificate, this.ToString());
        }

        public override string ToString()
        {
            return String.Format("UserId={0};ApplicationId={1};TimeSpan={2}", this.UserId, this.ApplicationId, this.TimeSpan);
        }

        
        public static Token Decrypt(string encryptedToken)
        {
            CryptographyHelper cryptographyHelper = new CryptographyHelper();
            X509Certificate2 certificate = cryptographyHelper.GetX509Certificate("CN=" + SecurityConfiguration.CertificateScheme);
            string decrypted = cryptographyHelper.Decrypt(certificate, encryptedToken);
            

            //Splitting it to dictionary
            Dictionary<string, string> dictionary = decrypted.ToDictionary();
            return new Token(dictionary["UserId"], dictionary["ApplicationId"], dictionary["TimeSpan"]);
        }
    }
    
}
