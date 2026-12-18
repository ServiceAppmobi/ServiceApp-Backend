using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using RoyalApps.Models;
using Xrm;
using System.Resources;

namespace RoyalApps.Helpers
{
    public static class EmailHelper
    {
        private const string Sender = "ServiceApp <notifications@serviceapp.mobi>";
        private const string ResendEndpoint = "https://api.resend.com/emails";

        private static void SendEmail(string recipient, string subject, string body)
        {
            var apiKey = ConfigurationManager.AppSettings["ResendApiKey"];
            if (String.IsNullOrWhiteSpace(apiKey))
                throw new ConfigurationErrorsException("ResendApiKey is not configured.");

            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var payload = new Dictionary<string, object>
            {
                { "from", Sender },
                { "to", new[] { recipient } },
                { "subject", subject ?? String.Empty },
                { "text", body ?? String.Empty }
            };
            var json = new JavaScriptSerializer().Serialize(payload);
            var bytes = Encoding.UTF8.GetBytes(json);
            var request = (HttpWebRequest)WebRequest.Create(ResendEndpoint);
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Accept = "application/json";
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + apiKey;
            request.ContentLength = bytes.Length;
            request.Timeout = 30000;
            using (var stream = request.GetRequestStream())
                stream.Write(bytes, 0, bytes.Length);

            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    using (var reader = new StreamReader(response.GetResponseStream()))
                        reader.ReadToEnd();
                    if ((int)response.StatusCode < 200 || (int)response.StatusCode >= 300)
                        throw new WebException("Resend rejected the email request with HTTP " + (int)response.StatusCode + ".");
                }
            }
            catch (WebException ex)
            {
                var response = ex.Response as HttpWebResponse;
                var status = response == null ? "network error" : "HTTP " + (int)response.StatusCode;
                throw new InvalidOperationException("Email delivery through Resend failed (" + status + ").", ex);
            }
        }

        /// <summary>Send the lead welcome email to the lead and administrator.</summary>
        public static void SendWelcomeEmail(Lead lead, string email, ResourceManager rm)
        {
            var emailText = "Szanowni Państwo,\r\n\r\nmamy przyjemność potwierdzić rejestracje konta dla użytkownika "
                + lead.FirstName + " " + lead.LastName + " w systemie ServiceApp.\r\n\r\n";
            emailText += "Dane rejestracyjne:\r\n\r\n";
            emailText += "Imię i Nazwisko: " + lead.FirstName + " " + lead.LastName + "\r\n";
            emailText += "Adres: " + lead.Address1_Line1 + " " + lead.Address1_Line2 + ", " + lead.Address1_City + " " + lead.Address1_Country + " " + lead.Address2_Country + "\r\n\r\n";
            emailText += "Nr. telefonu: " + lead.Telephone1 + " " + lead.Telephone2 + "\r\n";
            emailText += "E-mail: " + lead.EMailAddress1 + "\r\n\r\n";
            emailText += "Z wyrazami szacunku\r\n\r\nServiceApp";
            var subject = rm.GetString("LeadEmailSubject");
            SendEmail(lead.EMailAddress1, subject, emailText);
            SendEmail(email, subject, emailText);
        }

        /// <summary>Send the welcome email for users created from MD.</summary>
        public static void SendWelcomeEmailToUserFromMD(string email, int type, ResourceManager rm)
        {
            var emailText = "Szanowni Państwo,\r\n\r\nmamy przyjemność potwierdzić rejestracje konta w systemie ServiceApp.\r\n\r\n";
            emailText += "Dane rejestracyjne:\r\n\r\n";
            emailText += "Teraz możesz zalogować się do systemu. Jako login użyj " + (type == 1 ? "NIP" : "PESEL") + ".\r\n\r\n";
            emailText += "Z wyrazami szacunku\r\n\r\nServiceApp";
            SendEmail(email, rm.GetString("UserRegisterEmailSubject"), emailText);
        }

        /// <summary>Send the new-password email.</summary>
        public static void SendNewPassword(string email, string pass, ResourceManager rm)
        {
            var emailText = "Szanowni Państwo,\r\n\r\nNowe hasło do konta w systemie ServiceApp to:\r\n"
                + pass + "\r\n\r\nPowyższe hasło mogą Państwo zmienić w ustawieniach konta po zalogowaniu się do serwisu.";
            SendEmail(email, rm.GetString("ChangePasswordInfo"), emailText);
        }

        public static string RandomString(int size, bool lowerCase)
        {
            var builder = new StringBuilder();
            var random = new Random();
            for (int i = 0; i < size; i++)
                builder.Append(Convert.ToChar(Convert.ToInt32(Math.Floor(26 * random.NextDouble() + 65))));
            return lowerCase ? builder.ToString().ToLowerInvariant() : builder.ToString();
        }
    }
}