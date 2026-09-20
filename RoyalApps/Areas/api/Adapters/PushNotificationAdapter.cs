using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using NLog;
using RoyalApps.Areas.api.Models.NotificationsModel;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Web.Hosting;
using static PushSharp.Apple.ApnsHttp2Configuration;

namespace RoyalApps.Areas.api.Adapters
{
    /// <summary>
    /// PushNotificationAdapter
    /// </summary>
    public class PushNotificationAdapter : IPushNotificationAdapter
    {
        private string googleSenderAuthToken { get; set; }
        private string googleSenderId { get; set; }
        private ApnsServerEnvironment apnsEnviroment { get; set; }
        private string apnsCertyficateFilePath { get; set; }
        private string firebaseAppFilePath { get; set; }
        private string apnsCertyficatePassword { get; set; }
        private static Logger logger = LogManager.GetCurrentClassLogger();
        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource_english", Assembly.Load("app_globalresources"));

        /// <summary>
        /// Default constryctor
        /// PushNotificationAdapter required following entries in configuration (section appSettings):
        /// - googleSenderAuthToken
        /// - googleSenderId
        /// - apnsEnviroment (alowed values: "Sandbox", "Production")
        /// - apnsCertyficateFilePath
        /// - apnsCertyficatePassword
        /// If required entries are missing constructor throw technical exception
        /// </summary>
        /// <exception cref="ConfigurationErrorsException">Thrown where required configuration is missing</exception>
        /// <exception cref="ArgumentException">Thrown when apnsEnvironment contains value that is not allowed</exception>
        public PushNotificationAdapter()
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }
            if (ConfigurationManager.AppSettings[nameof(googleSenderAuthToken)] == null)
            {
                throw new ConfigurationErrorsException(nameof(googleSenderAuthToken));
            }

            if (ConfigurationManager.AppSettings[nameof(googleSenderId)] == null)
            {
                throw new ConfigurationErrorsException(nameof(googleSenderId));
            }

            if (ConfigurationManager.AppSettings[nameof(apnsEnviroment)] == null)
            {
                throw new ConfigurationErrorsException(nameof(apnsEnviroment));
            }

            if (ConfigurationManager.AppSettings[nameof(apnsCertyficateFilePath)] == null)
            {
                throw new ConfigurationErrorsException(nameof(apnsCertyficateFilePath));
            }
            if (ConfigurationManager.AppSettings[nameof(firebaseAppFilePath)] == null)
            {
                throw new ConfigurationErrorsException(nameof(firebaseAppFilePath));
            }

            googleSenderAuthToken = ConfigurationManager.AppSettings[nameof(googleSenderAuthToken)];
            googleSenderId = ConfigurationManager.AppSettings[nameof(googleSenderId)];
            apnsEnviroment = (ApnsServerEnvironment)Enum.Parse(typeof(ApnsServerEnvironment),
                ConfigurationManager.AppSettings[nameof(apnsEnviroment)]);
            apnsCertyficateFilePath = ConfigurationManager.AppSettings[nameof(apnsCertyficateFilePath)];
            apnsCertyficatePassword = ConfigurationManager.AppSettings[nameof(apnsCertyficatePassword)];
            firebaseAppFilePath = ConfigurationManager.AppSettings[nameof(firebaseAppFilePath)];

        }

        /// <summary>
        /// SendPush
        /// </summary>
        /// <param name="deviceRegistrations"></param>
        /// <param name="message"></param>
        /// <param name="pushType"></param>
        /// <param name="identifier"></param>
        /// <exception cref="ArgumentException">Thrown when device registration is null or message is null or empty</exception>
        public string SendPush(IEnumerable<DeviceRegistration> deviceRegistrations, string message, PushActionType pushType = PushActionType.None, string identifier = null)
        {
            if (deviceRegistrations == null || string.IsNullOrWhiteSpace(message) || (pushType != PushActionType.None && identifier == null))
            {
                return "Validation fault";
            }
            return SendFcmNotification(deviceRegistrations, message, pushType, identifier);
        }

        private string SendFcmNotification(IEnumerable<DeviceRegistration> deviceRegistrations, string message, PushActionType pushType = PushActionType.None, string identifier = null)
        {
            if (!deviceRegistrations.Any()) return "No devices";
            int sended = 0;
            try
            {
                string firebaseFilePath = HostingEnvironment.MapPath(firebaseAppFilePath);
                if (FirebaseApp.DefaultInstance == null)
                {
                    FirebaseApp.Create(new AppOptions()
                    {
                        Credential = GoogleCredential.FromFile(firebaseFilePath)
                    });
                }
                var data = new Dictionary<string, string>
                    {
                        { "alert", message }
                    };
                if (pushType != PushActionType.None)
                {
                    data.Add(pushType.ToString(), identifier);
                }
                foreach (var device in deviceRegistrations)
                {
                    var notification = new Message()
                    {
                        Data = data,
                        Notification = new Notification
                        {
                            Title = "Service App",
                            Body = message
                        },
                        Token = device.Handle
                    };
                    try
                    {
                        var result = FirebaseMessaging.DefaultInstance.SendAsync(notification).Result;
                        if (result != null) { sended++; }
                    }
                    catch 
                    {}
                }
                return $"Sended {sended} of {deviceRegistrations.Count()}";
            }
            catch
            {
                return "Critical error";
            }
        }
    }
}