using Microsoft.Xrm.Client;
using Microsoft.Xrm.Client.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Tooling.Connector;
using NLog;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Resources;
using Xrm;

namespace RoyalApps.Areas.api.Repositories
{
    /// <summary>
    /// BaseRepository
    /// </summary>
    public class BaseRepository
    {
        private static Logger logger = LogManager.GetCurrentClassLogger();

        protected ResourceManager errorCodeResources = new ResourceManager("Resources.ErrorCodesResource", Assembly.Load("app_globalresources"));
        protected ResourceManager resourceManager = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));
        public BaseRepository()
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                resourceManager = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
                errorCodeResources = new ResourceManager("Resources.ErrorCodesResource_" + cultureName, Assembly.Load("app_globalresources"));
            }
        }
        /// <summary>
        /// Get language OptionSetValue from culture
        /// </summary>
        /// <param name="culture"></param>
        /// <returns></returns>
        protected OptionSetValue GetLanguageOption(CultureInfo culture)
        {
            OptionSetValue language = new OptionSetValue(100000001);
            string passedLanguage = culture.ToString().ToLower();            
            passedLanguage = passedLanguage.Replace("_", "-");
            logger.Trace("GetLanguageOption: " + passedLanguage);
            //var connection = GetConnection();
            //var languages = new Dictionary<string, int?>();
            //using (var proxy = new OrganizationService(connection))
            //{
            //    using (var svcContext = new XrmServiceContext(proxy))
            //    {
            //        var attributeRequest = new RetrieveAttributeRequest
            //        {
            //            EntityLogicalName = "new_tematy_tlumaczenia",
            //            LogicalName = "new_jezyk",
            //            RetrieveAsIfPublished = true
            //        };
            //        var attributeResponse = (RetrieveAttributeResponse)proxy.Execute(attributeRequest);
            //        var attributeMetadata = (EnumAttributeMetadata)attributeResponse.AttributeMetadata;

            //        var optionList = (from o in attributeMetadata.OptionSet.Options
            //                          select new {Text = o.Label.UserLocalizedLabel.Label.ToLower(), Value = o.Value}).ToList();


            //        for (var i = 0; i < optionList.Count; i++)
            //        {
            //            if(!languages.ContainsKey(optionList[i].Text))
            //                languages.Add(optionList[i].Text, optionList[i].Value);
            //        }
            //        language = new OptionSetValue(Convert.ToInt32(languages[passedLanguage]));
            //    }
            //}
            //return language;


            if (passedLanguage == "pl-pl")
            {
                language = new OptionSetValue(100000000);
            }

            if (passedLanguage == "en-us" || passedLanguage == "en-gb" || passedLanguage == "en-US")
            {
                language = new OptionSetValue(100000001);
            }

            if (passedLanguage == "es-es")
            {
                language = new OptionSetValue(100000003);
            }
            if (passedLanguage == "es-ve")
            {
                language = new OptionSetValue(100000014);
            }

            if (passedLanguage == "es-la")
            {
                language = new OptionSetValue(100000002);
            }

            if (passedLanguage == "fr-fr")
            {
                language = new OptionSetValue(100000004);
            }

            if (passedLanguage == "fr-be")
            {
                language = new OptionSetValue(100000004);
            }

            if (passedLanguage == "pt-br")
            {
                language = new OptionSetValue(100000005);
            }

            if (passedLanguage == "pt-pt")
            {
                language = new OptionSetValue(100000006);
            }
            if (passedLanguage == "es-do")
            {
                language = new OptionSetValue(100000019);
            }
            if (passedLanguage == "es-ar")
            {
                language = new OptionSetValue(100000008);
            }
            if (passedLanguage == "es-uy")
            {
                language = new OptionSetValue(100000009);
            }
            if (passedLanguage == "es-py")
            {
                language = new OptionSetValue(100000010);
            }
            if (passedLanguage == "es-pe")
            {
                language = new OptionSetValue(100000011);
            }
            if (passedLanguage == "es-bo")
            {
                language = new OptionSetValue(100000012);
            }
            if (passedLanguage == "es-ec")
            {
                language = new OptionSetValue(100000013);
            }
            if (passedLanguage == "es-cl")
            {
                language = new OptionSetValue(100000015);
            }
            if (passedLanguage == "es-co")
            {
                language = new OptionSetValue(100000016);
            }
            if (passedLanguage == "es-mx")
            {
                language = new OptionSetValue(100000017);
            }
            if (passedLanguage == "es-gt")
            {
                language = new OptionSetValue(100000018);
            }
            if (passedLanguage == "jp-jp" || passedLanguage == "ja-jp")
            {
                language = new OptionSetValue(100000027);
            }
            if (passedLanguage == "cn-cn")
            {
                language = new OptionSetValue(100000030);
            }
            if (passedLanguage == "ru-ru")
            {
                language = new OptionSetValue(100000028);
            }
            if (passedLanguage == "tr-tr")
            {
                language = new OptionSetValue(100000029);
            }
            if (passedLanguage == "es-us")
            {
                language = new OptionSetValue(100000026);
            }
            if (passedLanguage.IndexOf("es") > -1)// as Discussed with PJ Sir for All Spanish
            {
                language = new OptionSetValue(100000014);
            }
            if (passedLanguage.IndexOf("zh") > -1)// as Discussed with PJ Sir for All Chinese
            {
                language = new OptionSetValue(100000030);
            }
            return language;
        }

        public CrmServiceClient Connection
        {
            get
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                return new CrmServiceClient(ConfigurationManager.ConnectionStrings["MicrosoftDynamicsCRM"].ConnectionString);
            }
        }


        /// <summary>
        /// Helper for order info
        /// CRM entity: new_z
        /// </summary>
        public class OrderInfoHelper
        {
            /// <summary>
            /// Order info status 
            /// CRM entity: new_z
            /// CRM field: statuscode
            /// </summary>
            public enum OrderInfoStatus
            {
                /// <summary>
                /// Order is active - waiating for provider approval
                /// </summary>
                Active = 1,

                /// <summary>
                /// Order is rejected by provider or is accpted by another provider
                /// </summary>
                Inactive = 100000000
            }
        }

        /// <summary>
        /// Helper for order info
        /// CRM entity: new_zlecenieuslugi
        /// </summary>
        public class OrderHelper
        {
            /// <summary>
            /// Order status 
            /// CRM entity: new_zlecenieuslugi
            /// CRM field: statuscode
            /// </summary>
            public enum OrderStatus
            {
                /// <summary>
                /// Order is active - waiating for provider approval
                /// </summary>
                Active = 1,

                /// <summary>
                /// Order is closed by client
                /// </summary>
                Closed = 100000000,

                /// <summary>
                /// Order is deleted by client
                /// </summary>
                Deleted = 100000001,

                /// <summary>
                /// Order is rejected by all providers
                /// </summary>
                Rejected = 100000002

            }
        }

        /// <summary>
        /// Translates rating values between Crm constants and rating(0-5) values
        /// </summary>
        public class RatingTranslator
        {
            /// <summary>
            /// Converts Crm constant value to rating value
            /// </summary>
            /// <param name="newPoziomzadowolenia">crm constant value</param>
            /// <returns></returns>
            public static int FromCrmRating(OptionSetValue newPoziomzadowolenia)
            {
                if (newPoziomzadowolenia == null) return -1;
                switch (newPoziomzadowolenia.Value)
                {
                    case 100000005:
                        return 0;
                    case 100000000:
                        return 1;
                    case 100000001:
                        return 2;
                    case 100000002:
                        return 3;
                    case 100000003:
                        return 4;
                    case 100000004:
                        return 5;
                    default:
                        return -1;
                }
            }

            /// <summary>
            /// Converts rating(0-5) value to Crm constant
            /// </summary>
            /// <param name="rating">rating value(0-5)</param>
            /// <returns></returns>
            public static OptionSetValue ToCrmRating(int rating)
            {
                OptionSetValue optionSetRating = null;
                switch (rating)
                {
                    case 0:
                        optionSetRating = new OptionSetValue(100000005);
                        break;
                    case 1:
                        optionSetRating = new OptionSetValue(100000000);
                        break;
                    case 2:
                        optionSetRating = new OptionSetValue(100000001);
                        break;
                    case 3:
                        optionSetRating = new OptionSetValue(100000002);
                        break;
                    case 4:
                        optionSetRating = new OptionSetValue(100000003);
                        break;
                    case 5:
                        optionSetRating = new OptionSetValue(100000004);
                        break;
                }
                return optionSetRating;
            }
        }

        /// <summary>
        /// Annotations details
        /// </summary>
        protected class AnnotationDetails
        {
            /// <summary>
            /// Note text
            /// </summary>
            public string NoteText { get; set; }

            /// <summary>
            /// Object identifier
            /// </summary>
            public Guid ObjectId { get; set; }
        }
    }
}