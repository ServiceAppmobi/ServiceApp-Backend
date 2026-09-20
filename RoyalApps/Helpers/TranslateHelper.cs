using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.ServiceModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Resources;

namespace RoyalApps.Helpers
{
    public static class TranslateHelper
    {
        public static void TanslateAccountType(List<AccountTypeModel> accountTypeList, string culture)
        {
            var cultureInfo = new CultureInfo(culture);
            var firstCharForResources = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
            ResourceManager dictionariesRM = new ResourceManager("Resources.Dictionaries_" + firstCharForResources, Assembly.Load("app_globalresources"));

            if (accountTypeList == null)
            {
                return;
            }

            foreach (var accountType in accountTypeList)
            {
                switch (accountType.id)
                {
                    case 100000009:
                        accountType.name = dictionariesRM.GetString("Customer", cultureInfo);
                        break;
                    case 100000006:
                        accountType.name = dictionariesRM.GetString("ServiceProvider", cultureInfo);
                        break;
                }
            }
        }

        public static void TanslateCountries(List<CountryModel> countryList, string culture)
        {
            var cultureInfo = new CultureInfo(culture);
            ResourceManager dictionariesRM = new ResourceManager("Resources.Dictionaries", Assembly.Load("app_globalresources"));
            foreach (var item in countryList)
            {
                switch (item.id.ToString())
                {
                    case "87434b4d-1970-e511-80e0-3863bb34ba68":
                        item.name = dictionariesRM.GetString("UK", cultureInfo);
                        break;
                    case "9cdc67ba-acc5-e511-80fc-3863bb358fa8":
                        item.name = dictionariesRM.GetString("PL", cultureInfo);
                        break;
                }
            }
        }

        /// <summary>
        /// Metoda tłumacząca elementy listy zleceń usług 
        /// </summary>
        /// <param name="services">lista usług</param>
        /// <param name="culture">parametr culture np. pl-PL na jaki język ma być wykonane tłumaczenie</param>
        public static void Translate(List<ServiceOrderToTranslate> services, string culture)
        {
            foreach (var serviceModel in services)
            {
                Guid guid;
                if (Guid.TryParse(serviceModel.countryId, out guid))
                {
                    var countries = new List<CountryModel>
                    {
                        new CountryModel()
                        {
                            name = serviceModel.country,
                            id = guid
                        }
                    };
                    TranslateHelper.TanslateCountries(countries, culture);
                    serviceModel.country = countries.First().name;
                }
            }
        }

        /// <summary>
        /// Translate UserProfile
        /// </summary>
        /// <param name="profile"></param>
        /// <param name="culture"></param>
        public static void Translate(UserProfileExtend profile, string culture)
        {
            Guid guid;
            if (Guid.TryParse(profile.CountryId, out guid))
            {
                var countries = new List<CountryModel>
                    {
                        new CountryModel()
                        {
                            name = profile.Country,
                            id = guid
                        }
                    };
                TranslateHelper.TanslateCountries(countries, culture);
                profile.Country = countries.First().name;
            }
        }

        /// <summary>
        /// Default culture string
        /// </summary>
        public const string DefaultCulture = "en-US";
    }
}