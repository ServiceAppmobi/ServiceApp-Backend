using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

using System.Configuration;
using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;
using Twilio.TwiML;
using Twilio.AspNet.Mvc;
using System.Net;

namespace RoyalApps.Helpers
{
    public static class TwilloSMSService
    {
        public static void SendNewPassword(string ToPhoneNumber, string pass)
        {
            try
            {
                var AccountSid = ConfigurationManager.AppSettings["TwilioAccountSid"];
                var authToken = ConfigurationManager.AppSettings["TwilioAuthToken"];
                TwilioClient.Init(AccountSid, authToken);
                var TwilioConfiguredPhoneNumber = ConfigurationManager.AppSettings["TwilioPhoneNumber"];

                string MessageBody = "Szanowni Państwo,\r\n\rNowe hasło do konta w systemie E-Zarzadca.net to:\n" + pass + "\n";
                MessageBody += "Powyższe hasło mogą Państwo zmienić w ustawieniach konta po zalogowaniu się do serwisu.";
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                var message = MessageResource.Create(
                              body: MessageBody,
                              from: new Twilio.Types.PhoneNumber(TwilioConfiguredPhoneNumber),
                              to: new Twilio.Types.PhoneNumber(ToPhoneNumber)
                              );

                var result = message.Sid;
            }
            catch(Exception)
            {
                
            }
        }
    }
}