using Newtonsoft.Json;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web;

namespace RoyalApps.Helpers
{
    public static class MapHelper
    {   

        /// <summary>
        /// Zwracany jest typ licznika
        /// </summary>
        /// <param name="counterType">typ licznika</param>
        /// <returns>string</returns>
        public static string GetCounterNameType(string counterType)
        {
            try
            {
                string counterName = string.Empty;

                switch(counterType)
                {
                    case "100000000":
                        counterName = "Licznik gazu";
                        break;
                    case "100000001":
                        counterName = "Licznik wody";
                        break;
                    case "100000002":
                        counterName = "Licznik Energi Elektrycznej";
                        break;
                }

                return counterName;

            }
            catch (Exception)
            {
                
                throw;
            }
        }

        /// <summary>
        /// Zwracany jest termin płatności dla czynszu
        /// </summary>
        /// <param name="paymentDays">ID terminu płatności dla czynszu</param>
        /// <returns>int</returns>
        public static int GetRentPaymentDays(int paymentDays)
        {
            try
            {
                int countDays = 0;

                switch (paymentDays)
                {
                    case 100000000:
                        countDays = 2;
                        break;
                    case 100000001:
                        countDays = 5;
                        break;
                    case 100000002:
                        countDays = 7;
                        break;
                    case 100000003:
                        countDays = 10;
                        break;
                    case 100000004:
                        countDays = 14;
                        break;
                    case 100000005:
                        countDays = 21;
                        break;
                    case 100000006:
                        countDays = 25;
                        break;
                    case 100000007:
                        countDays = 30;
                        break;
                    default:
                        countDays = 0;
                        break;
                }

                return countDays;
            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Staus wynajecie mieszkania
        /// </summary>
        /// <param name="statusId">Id statusu</param>
        /// <returns>string</returns>
        public static string GetLocalName(int statusId)
        {
            try
            {
                string statusName = string.Empty;

                switch (statusId)
                {
                    case 100000000:
                        statusName = "Wolne";
                        break;
                    case 100000001:
                        statusName = "Zarezerwowane";
                        break;
                    case 100000002:
                        statusName = "Wynajete";
                        break;
                }

                return statusName;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Status prawny dla piwnic
        /// </summary>
        /// <param name="statusId">id statusu</param>
        /// <returns>string</returns>
        public static string GetLegalStatusBasement(int statusId)
        {
            try
            {
                string statusName = string.Empty;

                switch (statusId)
                {
                    case 100000000:
                        statusName = "Nie wykupione";
                        break;
                    case 100000001:
                        statusName = "Wykupione";
                        break;
                }

                return statusName;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Status prawny garaży
        /// </summary>
        /// <param name="statusId">Id statusu</param>
        /// <returns>string</returns>
        public static string GetLegalStatusGarage(int statusId)
        {
            try
            {
                string statusName = string.Empty;

                switch (statusId)
                {
                    case 100000000:
                        statusName = "Nie wykupione";
                        break;
                    case 100000001:
                        statusName = "Wykupione";
                        break;
                }

                return statusName;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Status prawny parkingu
        /// </summary>
        /// <param name="statusId">Id statusu</param>
        /// <returns>string</returns>
        public static string GetLegalStatusParking(int statusId)
        {
            try
            {
                string statusName = string.Empty;

                switch (statusId)
                {
                    case 100000000:
                        statusName = "Nie wykupione";
                        break;
                    case 100000001:
                        statusName = "Wykupione";
                        break;
                }

                return statusName;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Typ płatności
        /// </summary>
        /// <param name="paymentTypeId">Typ płatności</param>
        /// <returns>string</returns>
        public static string GetPaymentType(int paymentTypeId)
        {
            try
            {
                string paymenTypeName = string.Empty;

                switch (paymentTypeId)
                {
                    case 100000000:
                        paymenTypeName = "Portal";
                        break;
                    case 100000001:
                        paymenTypeName = "Przelew bankowy";
                        break;
                    case 100000002:
                        paymenTypeName = "Gotówka";
                        break;
                }

                return paymenTypeName;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Rodzaj rachunku
        /// </summary>
        /// <param name="accountType">typ rachunku</param>
        /// <returns>string</returns>
        public static string GetAccountType(int accountTypeId)
        {
            try
            {
                string accountTypeName = string.Empty;

                switch (accountTypeId)
                {
                    case 100000000:
                        accountTypeName = "Faktura";
                        break;
                    case 100000001:
                        accountTypeName = "Rachunek";
                        break;
                    case 100000002:
                        accountTypeName = "Paragon";
                        break;
                }

                return accountTypeName;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Status płatności
        /// </summary>
        /// <param name="statusPayId">id płatności</param>
        /// <returns>string</returns>
        public static string GetStatusPay(int statusPayId)
        {
            try
            {
                string statusPayName = string.Empty;

                switch (statusPayId)
                {
                    case 100000000:
                        statusPayName = "Zapłacone";
                        break;
                    case 100000001:
                        statusPayName = "Niezapłacone";
                        break;
                }

                return statusPayName;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Typ aplikacji mobilnej
        /// </summary>
        /// <param name="system">id systemu aplikacji</param>
        /// <returns>int</returns>
        public static int GetMobile(string system)
        {
            try
            {
                int systemId = 0;

                switch (system)
                {
                    case "android":
                        systemId = 100000000;
                        break;
                    case "ios":
                        systemId = 100000002;
                        break;
                    case "windows":
                        systemId = 100000001;
                        break;
                }

                return systemId;

            }
            catch (Exception)
            {

                throw;
            }
        }

        /// <summary>
        /// Wartość zadowolenia z usługi
        /// </summary>
        /// <param name="ratingId">id wartości zadowolenia</param>
        /// <returns>int</returns>
        public static int GetRatingValue(int ratingId)
        {
            try
            {
                int ratingValue = 0;


                switch (ratingId)
                {
                    case 100000005:
                        ratingValue = 0;
                        break;
                    case 100000000:
                        ratingValue = 1;
                        break;
                    case 100000001:
                        ratingValue = 2;
                        break;
                    case 100000002:
                        ratingValue = 3;
                        break;
                    case 100000003:
                        ratingValue = 4;
                        break;
                    case 100000004:
                        ratingValue = 5;
                        break;
                    default:
                        ratingValue = 0;
                        break;
                }

                return ratingValue;

            }
            catch (Exception)
            {

                throw;
            }
        }

    }
}