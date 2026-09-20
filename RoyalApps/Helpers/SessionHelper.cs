using RoyalApps.Models;
using RoyalApps.Repostories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Microsoft.AspNet.Identity;
using Xrm;
using System.Globalization;

namespace RoyalApps.Helpers
{
    //plik Andrzeja
    [Serializable()]
    public class CurrentSession
    {
        public CurrentSession()
        {

        }

        // gets the current session.
        public static CurrentSession Current
        {
            get
            {
                CurrentSession session =
                  (CurrentSession)HttpContext.Current.Session["__CurrentSession__"];
                if (session == null)
                {
                    session = new CurrentSession();
                    HttpContext.Current.Session["__CurrentSession__"] = session;
                }
                return session;
            }
        }
    }

    public static class SessionHelper
    {
        /// <summary>
        /// Set dla konteneru sessji
        /// </summary>
        /// <param name="session">sessja</param>
        /// <param name="sessionContainer">kontener sessji</param>
        public static void SetSessionContainer(this HttpSessionStateBase session, SessionContainer sessionContainer)
        {
            session[SessionKeys.SessionContainer] = sessionContainer;
        }

        /// <summary>
        /// Pobranie istniejącej sessji lub jej utworzenie jeśli nie istnieje
        /// </summary>
        /// <param name="session">sessja</param>
        /// <param name="homeRepository">resposytorium home</param>
        /// <returns>SessionContainer</returns>
        public static SessionContainer GetSessionContainer(this HttpSessionStateBase session, IHomeRepository homeRepository)
        {
            try
            {
                var sessionContainer = session[SessionKeys.SessionContainer] as SessionContainer == null ? null
                    : session[SessionKeys.SessionContainer] as SessionContainer;

                // jesli sesja nie istnieje tworzymy ją
                if (sessionContainer == null && HttpContext.Current != null)
                {           
                    var loggedUserId = HttpContext.Current.User.Identity.GetUserId();
                    sessionContainer = new SessionContainer();                
                    sessionContainer.UserDetails = homeRepository.LoggedUserDetails(loggedUserId);
                    sessionContainer.UserStatus = homeRepository.CheckIfUserCommunityIsActive(loggedUserId);  
                
                    // sprawdzenie czy użytkownik może być lokatorem
                    sessionContainer.CanUserBeTenant = homeRepository.CheckIfUserIsTenant(sessionContainer.UserDetails.useridcrm);
                
                    // sprawdzenie czy użytkownik może być administratorem
                    sessionContainer.CanUserBeAdmin = homeRepository.IsUserAdmin(loggedUserId);                
                
                    // ustawienie wstępne jako administrator w przypadku braku lokalów
                    if (sessionContainer.CanUserBeTenant == false && sessionContainer.CanUserBeAdmin == true)
                    {
                        sessionContainer.IsUserAdmin = true;
                    }
                
                    // ustawienie jako lokator
                    if (sessionContainer.CanUserBeTenant == true)
                    {
                        sessionContainer.IsUserAdmin = false;
                    }
                
                    // pobranie wspólnot dla których użytkownik jest kontaktem podstawowym lub siedzi w zarządzie
                    sessionContainer.Communities = (sessionContainer.IsUserAdmin == true) ? homeRepository.GetCommunitiesByUser(loggedUserId) : null;                
                    sessionContainer.UserPanel = homeRepository.SetUserPanel(sessionContainer.UserDetails, sessionContainer.IsUserAdmin);
                
                    // ustawienie czasu do przeglądania danych wstecz
                    sessionContainer.UserPackageNarrow = homeRepository.GetPackageNarrow(sessionContainer.UserPanel);
                
                    // wybranie wspólnoty do podglądu dla administraotra
                    if (sessionContainer.ChosenCommunity == null && sessionContainer.Communities != null)
                    {
                        sessionContainer.ChosenCommunity = sessionContainer.Communities.FirstOrDefault();
                    }
                    sessionContainer.BasicUserOption = sessionContainer.UserPanel;

                    // pobieramy informacje o kontakcie
                    sessionContainer.Contact = homeRepository.GetContact(sessionContainer);
                
                    // pobieramy informację o walucie dla aktywnie zalogowanej osoby
                    IList<Account> Account = homeRepository.AccountCommunityInformations(loggedUserId);
                    if(Account != null)
                        sessionContainer.Currency = homeRepository.GetCurrency(Account[0].new_Cennik.Id);

                    // ustawienie początkowej daty kalendarza
                    sessionContainer.CalendardStartDate = DateTime.Now.Date;

                    session.SetSessionContainer(sessionContainer);
                }

                return sessionContainer;
            }
            catch (Exception ex)
            {               
                throw;
            }
        }

        /// <summary>
        /// Ustawienie użytkownika jako lokatora
        /// </summary>
        /// <param name="session">sesja</param>
        /// <param name="sessionContainer">kontener sessij</param>
        /// <param name="homeRepository">resposytorium home</param>
        public static void SetUserAsTenant(this HttpSessionStateBase session, SessionContainer sessionContainer, IHomeRepository homeRepository)
        {
            sessionContainer.IsUserAdmin = false;
            sessionContainer.Communities = null;
            sessionContainer.ChosenCommunity = null;
            sessionContainer.UserPanel = homeRepository.SetUserPanel(sessionContainer.UserDetails, sessionContainer.IsUserAdmin);
            sessionContainer.UserPackageNarrow = homeRepository.GetPackageNarrow(sessionContainer.UserPanel);
            session[SessionKeys.SessionContainer] = null;
            session[SessionKeys.SessionContainer] = sessionContainer;
        }

        /// <summary>
        /// Ustawienie użytkownika jako administratora
        /// </summary>
        /// <param name="session">sesja</param>
        /// <param name="sessionContainer">kontener sesji</param>
        /// <param name="homeRepository">reposytorium home</param>
        public static void SetUserAsAdmin(this HttpSessionStateBase session, SessionContainer sessionContainer, IHomeRepository homeRepository)
        {
            var loggedUserId = HttpContext.Current.User.Identity.GetUserId();

            sessionContainer.IsUserAdmin = true;
            sessionContainer.Communities = homeRepository.GetCommunitiesByUser(loggedUserId);
            sessionContainer.UserDetails = homeRepository.LoggedUserDetails(loggedUserId);
            sessionContainer.UserStatus = homeRepository.CheckIfUserCommunityIsActive(loggedUserId);
            sessionContainer.UserPanel = homeRepository.SetUserPanel(sessionContainer.UserDetails, sessionContainer.IsUserAdmin);
            sessionContainer.UserPackageNarrow = homeRepository.GetPackageNarrow(sessionContainer.UserPanel);

            if (sessionContainer.ChosenCommunity == null && sessionContainer.Communities != null)
            {
                sessionContainer.ChosenCommunity = sessionContainer.Communities.FirstOrDefault();
            }

            // ustawienie sesji po modyfikacji na nowo
            session[SessionKeys.SessionContainer] = null;
            session[SessionKeys.SessionContainer] = sessionContainer;
        }

        /// <summary>
        /// Ustawienie wybranej wspólnoty po której admin uzyskuje informacje
        /// </summary>
        /// <param name="session">sesja</param>
        /// <param name="sessionContainer">kontener sesji</param>
        /// <param name="homeRepository">repozytorium home</param>
        /// <param name="communityId">Id wspólnoty</param>
        public static void SetChosenCommunity(this HttpSessionStateBase session, SessionContainer sessionContainer, IHomeRepository homeRepository, string communityId)
        {
            sessionContainer.ChosenCommunity = homeRepository.GetSelectedCommunity(communityId);
            session[SessionKeys.SessionContainer] = null;
            session[SessionKeys.SessionContainer] = sessionContainer;
        }

        public static class SessionKeys
        {
            public const string SessionContainer = "SessionContainer";
        }
    }
}