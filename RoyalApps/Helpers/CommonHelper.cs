using NHibernate;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Web;
using System.Threading.Tasks;
using System.ComponentModel;
using System.Threading;
using System.IO;
using System.Net.Mime;
using System.IO.Compression;
using System.Resources;
using System.Reflection;
using Ninject.Activation;
using System.Web.Script.Serialization;

namespace RoyalApps.Helpers
{
    public static class CommonHelper
    {

        /// <summary>
        /// Mapowanie listy języków z kodu języka na Id
        /// </summary>
        /// <param name="languageCode">kod języka</param>
        /// <returns>int</returns>
        public static int TransformLanguageFromCodeToId(string languageCode)
        {
            int languageId;

            switch(languageCode)
            {
                case "pl":
                    languageId = 100000000;
                    break;
                case "en":
                    languageId = 100000001;
                    break;
                default:
                    languageId = 100000000;
                    break;
            }

            return languageId;
        }

        /// <summary>
        /// Mapowanie listy języków z Id języka na kod
        /// </summary>
        /// <param name="languageId">id języka</param>
        /// <returns>string</returns>
        public static string TransformLanguageFromIdToCode(int languageId)
        {
            string languageCode;

            switch (languageId)
            {
                case 100000000:
                    languageCode = "pl";
                    break;
                case 100000001:
                    languageCode = "en";
                    break;
                default:
                    languageCode = "pl";
                    break;
            }

            return languageCode;
        }

        /// <summary>
        /// Metoda mapuje dostępne pakiety na odpowiedni język
        /// </summary>
        /// <param name="package">Nazwa pakietu</param>
        /// <param name="rm">obiekt języka</param>
        /// <returns>string</returns>
        public static string TransformPackage(string package, ResourceManager rm)
        {
            switch (package)
            {
                case "Minimalny":
                    package = rm.GetString("Minimum");
                    break;
                case "Podstawowy":
                    package = rm.GetString("Basic");
                    break;
                case "Profesjonalny":
                    package = rm.GetString("Professional");
                    break;
                case "Biznesowy":
                    package = rm.GetString("Business");
                    break;
                case "Admin":
                    package = rm.GetString("Admin");
                    break;
            }

            return package;
        }

        /// <summary>
        /// Metoda mapuje dostępne pakiety na odpowiedni język
        /// </summary>
        /// <param name="rolename">Name of Role</param>
        /// <returns>string</returns>
        public static string TransformRoleEnglishToPolish(string rolename)
        {
            switch (rolename)
            {
                case "Minimum":
                    rolename = "Minimalny";
                    break;
                case "Basic":
                    rolename = "Podstawowy";
                    break;
                case "Professional":
                    rolename = "Profesjonalny";
                    break;
                case "Business":
                    rolename = "Biznesowy";
                    break;
                case "Admin":
                    rolename = "Admin";
                    break;
                case "Community":
                    rolename = "Wspolnota";
                    break;
                case "Tenant":
                    rolename = "Lokator";
                    break;
            }

            return rolename;
        }
        /// <summary>
        /// Generowanie hasła
        /// </summary>
        /// <param name="size">długość hasła</param>
        /// <returns>string</returns>
        public static string GeneratePassword(int size)
        {
            Random random = new Random((int)DateTime.Now.Ticks);
            StringBuilder builder = new StringBuilder();
            char ch;
            for (int i = 0; i < size; i++)
            {
                ch = Convert.ToChar(Convert.ToInt32(Math.Floor(26 * random.NextDouble() + 65)));
                builder.Append(ch);
            }

            return builder.ToString().ToLower();
        }

        /// <summary>
        /// Sprawdzamy czy info poszło z serwerów Przelewy24
        /// </summary>
        /// <param name="ip">adres ip</param>
        /// <returns>bool</returns>
        public static bool CheckIfIpIsCorrect(string ip)
        {
            List<string> ipRange = new List<string>();
            ipRange.Add("217.168.139.48");
            ipRange.Add("217.168.139.49");
            ipRange.Add("217.168.139.50");
            ipRange.Add("217.168.139.51");
            ipRange.Add("217.168.139.52");
            ipRange.Add("217.168.139.53");
            ipRange.Add("217.168.139.54");
            ipRange.Add("217.168.139.55");
            ipRange.Add("217.168.128.198");
            ipRange.Add("217.168.128.199");
            ipRange.Add("217.168.128.200");
            ipRange.Add("217.168.128.201");
            ipRange.Add("217.168.128.202");
            ipRange.Add("91.216.191.181");
            ipRange.Add("91.216.191.182");
            ipRange.Add("91.216.191.183");
            ipRange.Add("91.216.191.184");
            ipRange.Add("91.216.191.185");

            return ipRange.Contains(ip) ? true : false;
        }

    }
}