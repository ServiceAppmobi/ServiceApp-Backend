using RoyalApps.Areas.api.Consts;
using System;

namespace RoyalApps.Areas.api.Models.CreditCardModel
{
    /// <summary>
    /// Credit card
    /// </summary>
    public class CreditCard : CreditCardBase
    {
        /// <summary>
        /// Credit card type identifier
        /// </summary>
        public int Type { get; set; }

        /// <summary>
        /// Name
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Expiration month - number
        /// </summary>
        public int ExpMonth { get; set; }

        /// <summary>
        /// Expiration year - number
        /// </summary>
        public int ExpYear { get; set; }

        /// <summary>
        /// CVV
        /// </summary>
        public string CVV { get; set; } 

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(CreditCard model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (model.Name == null)
            {
                return CommonConsts.E283;
            }

            if (model.Name.Trim().Length < 1 && model.Name.Trim().Length > 100)
            {
                return CommonConsts.E284;
            }

            if (model.Number == null)
            {
                return CommonConsts.E285;
            }

            if (model.Number.Trim().Length != 16)
            {
                return CommonConsts.E286;
            }

            long number = 0;
            if (!Int64.TryParse(model.Number, out number))
            {
                return CommonConsts.E287;
            }

            if (model.ExpMonth < 1 || model.ExpMonth > 12)
            {
                return CommonConsts.E288;
            }

            if (model.ExpYear < 11 || model.ExpYear > 50)
            {
                return CommonConsts.E289;
            }

            int CVV = 0;
            if (!Int32.TryParse(model.CVV , out CVV) || (CVV < 100 || CVV > 999))
            {
                return CommonConsts.E292;
            }

            return string.Empty;
        }
    }

    /// <summary>
    /// Credit card header
    /// </summary>
    public class CreditCardHeader : CreditCardBase
    {
        /// <summary>
        /// Expiration date
        /// </summary>
        public string ExpirationDate { get; set; }

        /// <summary>
        /// Card type
        /// </summary>
        public string CardType { get; set; }
        
    }

    /// <summary>
    /// Credit card base class
    /// </summary>
    public class CreditCardBase
    {
        /// <summary>
        /// Card number
        /// </summary>
        public string Number { get; set; }

    }
}