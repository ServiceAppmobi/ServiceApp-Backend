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
using RoyalApps.Models;
using Xrm;
using System.Resources;
using System.Configuration;

namespace RoyalApps.Helpers
{
    public static class EmailHelper
    {
        /// <summary>
        /// Wysłanie maila powitalnego po rejestracji leada
        /// </summary>
        /// <param name="lead">obiekt Lead</param>
        /// <param name="email">adres e-mail</param>
        /// <param name="rm">resources</param>
        public static void SendWelcomeEmail(Lead lead, string email, ResourceManager rm)
        {
            // ustawianie odbiorcy i nadawcy maila
            var fromAddress = new MailAddress("powiadomienia@izarzadca.pl", "Portal IZarzadca.pl");
            var toAddress = new MailAddress(lead.EMailAddress1);
            var toAdmin = new MailAddress(email);

            // ustawienie hasła do konta nadawcy + informacje potrzebne do utworzenia klienta SMTP
            string fromPassword = ConfigurationManager.AppSettings["EmailSenderPassword"];
            var smtp = new SmtpClient
            {
                Host = "smtp.izarzadca.pl",
                Port = 587,
                EnableSsl = false,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(fromAddress.Address, fromPassword)
            };

            // treść maila
            string emailText = "Szanowni Państwo,\r\n\r\nmamy przyjemność potwierdzić rejestracje konta dla użytkownika " + lead.FirstName + " " + lead.LastName + " w systemie IZarzadca.pl\r\n\r\n";
            emailText += "Dane rejestracyjne:\r\n\r\n";
            emailText += "Imię i Nazwisko: " + lead.FirstName + " " + lead.LastName + "\r\n";
            emailText += "Adres: " + lead.Address1_Line1 + " " + lead.Address1_Line2 + ", " + lead.Address1_City + " " + lead.Address1_Country + " " + lead.Address2_Country + "\r\n\r\n";
            emailText += "Nr. telefonu: " + lead.Telephone1 + " " + lead.Telephone2 + "\r\n";
            emailText += "E-mail: " + lead.EMailAddress1 + "\r\n\r\n";
            emailText += "Z wyrazami szacunku\r\n\r\nSystem IZarzadca.pl\r\nal. Solidarności 149/70, 00-898 Warszawa.\r\nwww.izarzadca.pl  biuro@izarzadca.pl\r\nNIP 113-229-73-80";

            //utworzenie wiadomości
            using (var message = new MailMessage(fromAddress, toAddress)
            {
                Subject = rm.GetString("LeadEmailSubject"),
                Body = emailText
            })
            {
                //wysłanie wiadomości
                string userToken = "user" + RandomString(4, true);
                smtp.Send(message);
            }

            // utworzenie i wysłanie do Admina
            using (var message = new MailMessage(fromAddress, toAdmin)
            {
                Subject = rm.GetString("LeadEmailSubject"),
                Body = emailText
            })
            {
                //wysłanie wiadomości
                string userToken = "user" + RandomString(4, true);
                smtp.Send(message);
            }
        }

        /// <summary>
        /// Wysłanie maila powitalnego dla osób mających nowego konto utworzone w MD
        /// </summary>
        /// <param name="email">adres email</param>
        /// <param name="type">typ</param>
        /// <param name="rm">resources</param>
        public static void SendWelcomeEmailToUserFromMD(string email, int type, ResourceManager rm)
        {
            //ustawianie odbiorcy i nadawcy maila
            var fromAddress = new MailAddress("ezarzadcanet@gmail.com", "Ezarzadca Net");
            var toAddress = new MailAddress(email, email);
            string fromPassword = ConfigurationManager.AppSettings["EmailSenderPasswordLegacy"];
            //informacje potrzebne do utworzenia klienta SMTP
            var smtp = new SmtpClient
            {
                Host = "smtp.gmail.com",
                Port = 587,
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(fromAddress.Address, fromPassword)
            };
            string emailText = "Szanowni Państwo,\r\n\r\nmamy przyjemność potwierdzić rejestracje konta w systemie E-Zarzadca.net\r\n\r\n";
            emailText += "Dane rejestracyjne:\r\n\r\n";
            emailText += "Teraz możesz zalogować się na stronie: http://e-zarzadca.azurewebsites.net jako login i hasło wpisując " + (type == 1 ? "NIP" : "PESEL") + "\r\n\r\n";
            emailText += "Z wyrazami szacunku\r\n\r\nSystem E-Zarzadca.net\r\nal. Solidarności 149/70, 00-898 Warszawa.\r\nwww.E-Zarzadca.net  biuro@e-zarzadca.net\r\nNIP 113-229-73-80";

            //utworzenie wiadomości
            using (var message = new MailMessage(fromAddress, toAddress)
            {
                Subject = rm.GetString("UserRegisterEmailSubject"),
                Body = emailText
            })
            {
                //wysłanie wiadomości
                string userToken = "user" + RandomString(4, true);
                smtp.Send(message);
            }
        }

        /// <summary>
        /// Wysłanie nowego hasła
        /// </summary>
        /// <param name="email">email</param>
        /// <param name="pass">hasło</param>
        /// <param name="rm">obiekt resources</param>
        public static void SendNewPassword(string email, string pass, ResourceManager rm)
        {
            //ustawianie odbiorcy i nadawcy maila
            var fromAddress = new MailAddress("serviceapp@propertiesplatform.com", "Ezarzadca Net");
            var toAddress = new MailAddress(email, email);
            string fromPassword = ConfigurationManager.AppSettings["EmailSenderPasswordLegacy2"];
            //informacje potrzebne do utworzenia klienta SMTP
            var smtp = new SmtpClient
            {
                Host = "smtp.gmail.com",
                Port = 587,
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(fromAddress.Address, fromPassword)
            };
            string emailText = "Szanowni Państwo,\r\n\rNowe hasło do konta w systemie E-Zarzadca.net to:\n"+pass +"\n";
            emailText+= "Powyższe hasło mogą Państwo zmienić w ustawieniach konta po zalogowaniu się do serwisu.";

            //utworzenie wiadomości
            using (var message = new MailMessage(fromAddress, toAddress)
            {
                Subject = rm.GetString("ChangePasswordInfo"),
                Body = emailText
            })
            {
                //wysłanie wiadomości
                smtp.Send(message);
            }
        }
        
        /// <summary>
        /// GEnerowanie losowego ciągu znaków
        /// </summary>
        /// <param name="size">rozmiar</param>
        /// <param name="lowerCase">małe znaki</param>
        /// <returns>string</returns>
        public static string RandomString(int size, bool lowerCase)
        {
            StringBuilder builder = new StringBuilder();
            Random random = new Random();
            char ch;
            for (int i = 0; i < size; i++)
            {
                ch = Convert.ToChar(Convert.ToInt32(Math.Floor(26 * random.NextDouble() + 65)));
                builder.Append(ch);
            }
            if (lowerCase)
                return builder.ToString().ToLower();
            return builder.ToString();
        }
    }
}