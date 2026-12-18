using System;
using System.Configuration;
using System.IO;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using RoyalApps.Models;
using System.Resources;

namespace RoyalApps.Helpers
{
    public static class EmailHelper
    {
        private const string DefaultSender = "ServiceApp <notifications@serviceapp.mobi>";

        /// <summary>Send email through the verified ServiceApp domain using Resend.</summary>
        public static void SendEmail(string toEmail, string subject, string body, bool isHtml)
        {
            if (string.IsNullOrWhiteSpace(toEmail)) throw new ArgumentException("Recipient email is required.", "toEmail");
            var apiKey = ConfigurationManager.AppSettings["ResendApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "REPLACE_ON_SERVER")
                throw new ConfigurationErrorsException("ResendApiKey is not configured.");

            var sender = ConfigurationManager.AppSettings["ResendFrom"];
            if (string.IsNullOrWhiteSpace(sender) || sender == "REPLACE_ON_SERVER") sender = DefaultSender;

            var payload = new
            {
                from = sender,
                to = new[] { toEmail },
                subject = subject ?? string.Empty,
                html = isHtml ? body : null,
                text = isHtml ? null : body
            };
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(payload));
            var request = (HttpWebRequest)WebRequest.Create("https://api.resend.com/emails");
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Accept = "application/json";
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + apiKey;
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            request.ContentLength = bytes.Length;

            using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
            try
            {
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var responseStream = response.GetResponseStream())
                using (var reader = new StreamReader(responseStream))
                {
                    var responseBody = reader.ReadToEnd();
                    if ((int)response.StatusCode < 200 || (int)response.StatusCode >= 300)
                        throw new InvalidOperationException("Resend email delivery failed with HTTP " + (int)response.StatusCode + ".");
                }
            }
            catch (WebException ex)
            {
                var status = ex.Response as HttpWebResponse;
                var code = status == null ? "network error" : "HTTP " + (int)status.StatusCode;
                throw new InvalidOperationException("Resend email delivery failed (" + code + ").", ex);
            }
        }

        /// <summary>Welcome email after lead registration.</summary>
        public static void SendWelcomeEmail(Lead lead, string email, ResourceManager rm)
        {
            string emailText = "Szanowni Państwo,\r\n\r\nmamy przyjemność potwierdzić rejestracje konta dla użytkownika " + lead.FirstName + " " + lead.LastName + " w systemie ServiceApp\r\n\r\n";
            emailText += "Dane rejestracyjne:\r\n\r\n";
            emailText += "Imię i Nazwisko: " + lead.FirstName + " " + lead.LastName + "\r\n";
            emailText += "Adres: " + lead.Address1_Line1 + " " + lead.Address1_Line2 + ", " + lead.Address1_City + " " + lead.Address1_Country + " " + lead.Address2_Country + "\r\n\r\n";
            emailText += "Nr. telefonu: " + lead.Telephone1 + " " + lead.Telephone2 + "\r\n";
            emailText += "E-mail: " + lead.EMailAddress1 + "\r\n\r\n";
            emailText += "Z wyrazami szacunku\r\n\r\nServiceApp\r\nhttps://serviceapp.mobi";
            SendEmail(lead.EMailAddress1, rm.GetString("LeadEmailSubject"), emailText, false);
            SendEmail(email, rm.GetString("LeadEmailSubject"), emailText, false);
        }

        /// <summary>Welcome email for users created from management directory.</summary>
        public static void SendWelcomeEmailToUserFromMD(string email, int type, ResourceManager rm)
        {
            string emailText = "Szanowni Państwo,\r\n\r\nmamy przyjemność potwierdzić rejestracje konta w systemie ServiceApp\r\n\r\n";
            emailText += "Dane rejestracyjne:\r\n\r\n";
            emailText += "Teraz możesz zalogować się na stronie https://serviceapp.mobi jako login i hasło wpisując " + (type == 1 ? "NIP" : "PESEL") + "\r\n\r\n";
            emailText += "Z wyrazami szacunku\r\n\r\nServiceApp\r\nhttps://serviceapp.mobi";
            SendEmail(email, rm.GetString("UserRegisterEmailSubject"), emailText, false);
        }

        /// <summary>Send password reset information.</summary>
        public static void SendNewPassword(string email, string pass, ResourceManager rm)
        {
            string emailText = "Szanowni Państwo,\r\n\r\nNowe hasło do konta w systemie ServiceApp to:\n" + pass + "\n";
            emailText += "Powyższe hasło mogą Państwo zmienić w ustawieniach konta po zalogowaniu się do serwisu.";
            SendEmail(email, rm.GetString("ChangePasswordInfo"), emailText, false);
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