using RoyalApps.Areas.API.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using RoyalApps.Areas.api.Models.AccountModel;
using RoyalApps.Areas.api.Models.CommunityModel;
using RoyalApps.Areas.api.Models.ResponseModel;
using RoyalApps.Model;
using Xrm;

namespace RoyalApps.Areas.API.Repostories
{
    /// <summary>
    /// Community repository interface 
    /// </summary>
    public interface ICommunityApiRepository
    {
        /// <summary>
        /// Check if user is community member
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        bool CheckIfCommunityMember(Guid userId);

        /// <summary>
        /// Get community announcements
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        List<CommunityAnnouncement> GetAnnouncements(Guid userId);

        /// <summary>
        /// Get user failure reports 
        /// </summary>
        /// <returns></returns>
        List<FailureReports> GetFailureReports(Guid userId);

        /// <summary>
        /// Get community contact details
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        CommunityModel GetContactDetails(Guid userId);

        /// <summary>
        /// Get community board members
        /// </summary>
        /// <param name="userId"></param>
        /// <returns></returns>
        List<BoardMember> GetCommunityBoardMembers(Guid userId);

        /// <summary>
        /// Register report
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="report"></param>
        /// <param name="culture"></param>
        /// <returns></returns>
        OperationResult<string>  RegisterFailureReport(Guid userId, RegisterReport report, CultureInfo culture);

        Account GetCommunity(Guid communityId, Guid chosenCommunityId, bool IsUserAdmin);
        new_ksiegowy GetAccountant(Guid communityId, Guid chosenCommunityId, bool IsUserAdmin);
        IList<Contact> GetCommunityMembers(Guid communityId);
        IList<Contact> GetCommunityManagement(Guid communityId, Guid chosenCommunityId, bool IsUserAdmin);

        ResponseModel AddAdvance(AddAdvanceRequest request);
        // public ResponseModel AddUserToStripe(Guid userId)
    }
}
