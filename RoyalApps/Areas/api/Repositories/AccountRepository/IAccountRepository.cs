using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.CreditCardModel;
using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Model;

namespace RoyalApps.Areas.api.Repositories.INotificationsRepository
{
    /// <summary>
    /// IAccountRepository
    /// </summary>
    public interface IAccountRepository
    {
        /// <summary>
        /// Get user details
        /// </summary>
        /// <param name="id"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        UserProfileExtend GetUserData(Guid id, CultureInfo culture);

        /// <summary>
        /// Get user emails
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        List<EmailModel> GetEmails(Guid id);

        /// <summary>
        /// Get user apartments list
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        List<ApartmentInfo> GetUserApartmentsList(Guid id);

        /// <summary>
        /// Update user details
        /// </summary>
        /// <param name="userProfile"></param>
        /// <param name="culture"></param>
        /// <param name="id"></param>
        /// <param name="lat"></param>
        /// <param name="lng"></param>
        /// <returns></returns>
        BaseOperationResult UpdateUserData(UserProfileExtend userProfile, Guid id, CultureInfo culture, double lat, double lng);

        /// <summary>
        /// Password reset
        /// </summary>
        /// <param name="login"></param>
        /// <param name="email"></param>
        /// <param name="newPassword"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        BaseOperationResult PasswordReset(string login, string email, string newPassword, CultureInfo culture);

        /// <summary>
        /// Delete contact
        /// </summary>
        /// <param name="contactId"></param>
        /// <returns></returns>
        ResponseModel DeleteContact(Guid contactId);
        /// <summary>
        /// Register credit card
        /// </summary>
        /// <param name="creditCard"></param>
        /// <param name="contactId"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        BaseOperationResult RegisterCreditCard(CreditCard creditCard, Guid contactId, CultureInfo culture);

        /// <summary>
        /// Delete credit card
        /// </summary>
        /// <param name="contactId"></param>
        /// <returns></returns>
        bool DeleteCreditCard(Guid contactId);

        /// <summary>
        /// Upload user photo
        /// </summary>
        /// <param name="userGuid"></param>
        /// <param name="imageString"></param>
        /// <returns></returns>
        ResponseModel UploadUserPhoto(Guid userGuid, UploadUserPhoto request);

        /// <summary>
        /// Delete user photo
        /// </summary>
        /// <param name="userGuid"></param>
        /// <returns></returns>
        ResponseModel DeleteUserPhoto(Guid userGuid);

        /// <summary>
        /// Get value from field Service Enabled
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        ServiceEnabledResponse GetServiceEnableValue(Guid userId);

        /// <summary>
        /// Checks whether the given user has confirmed email
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        bool IsEmailConfirmed(string userId);

        ResponseModel AddUser(Aspnetuserdetails apAspnetuserdetails);

        string TryGetCurrencysymbols(string ISOCurrencySymbol);
        HomeScreenModel GetHomeScreenData(Guid userId, Guid apartmentId, CultureInfo culture);
        object GetHomeScreenData2(Guid userId, CultureInfo culture);
        // ResponseModel GetUserPhoto(string userCrmId);
    }
}