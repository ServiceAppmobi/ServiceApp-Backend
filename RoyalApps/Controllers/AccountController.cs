using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using System.Threading.Tasks;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.Owin.Security;
using Microsoft.Owin.Security.Cookies;
using Microsoft.Owin.Security.OAuth;
using RoyalApps.Models;
using RoyalApps.Providers;
using RoyalApps.Results;
using NHibernate;
using RoyalApps.Repostories;
using NHibernate.Linq;
using RoyalApps.Model;
using System.Text;
using RoyalApps.Helpers;
using RoyalApps.ViewModels.AccountViewModels;
using System.Resources;
using System.Reflection;
using Facebook;
using Microsoft.AspNet.Identity.Owin;
using RoyalApps.Areas.API.Models;
using System.Data.SqlClient;

namespace RoyalApps.Controllers
{
   
    public class AccountController : Controller
    {
        private readonly IHomeRepository _homeRepository;
        //private readonly Areas.API.Repostories.IRegisterApiRepository registerApiRepository;

        //Deklaracja Resource
        ResourceManager rm = new ResourceManager("Resources.Resource", Assembly.Load("app_globalresources"));

        public AccountController(ISession session, IHomeRepository homeRepository) //, Areas.API.Repostories.IRegisterApiRepository registerApiRepository)
        {
            var culture = System.Web.HttpContext.Current.Request.Headers;
            if (!string.IsNullOrEmpty(culture["culture"]))
            {
                var cultureInfo = new System.Globalization.CultureInfo(culture["culture"].Replace('_', '-'));
                var cultureName = cultureInfo.EnglishName.Split('(')[0].Trim().ToLower();
                rm = new ResourceManager("Resources.Resource_" + cultureName, Assembly.Load("app_globalresources"));
            }

            UserManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new ApplicationDbContext()));
            dbContext = new ApplicationDbContext();
            _session = session;
            _homeRepository = homeRepository;
            //this.registerApiRepository = registerApiRepository;

            //Xrm.new_kodweryfikacyjny codeVerification = registerApiRepository.GetActualCodeVerification();
            //string msg = "code:";
            //Areas.api.Helpers.SmsHelper.SendSMS("353877889225", $"{msg} {codeVerification.new_Kodweryfikacyjny}", new System.Net.WebClient());
        }

        public UserManager<ApplicationUser> UserManager { get; private set; }
        public ApplicationDbContext dbContext { get; set; }
        public ISession _session;

        //
        // GET: /Account/Login
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.EmailChangeMessage = TempData["EmailChangeMessage"];
            return View();
        }

        //
        // POST: /Account/Login
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Login(LoginViewModel model, string returnUrl)
        {
            //TwilloSMSService.SendNewPassword("+919925023386", "*143*");
            if (ModelState.IsValid)
            {
                var userAdded = true;//_homeRepository.AddExistingUser(model.UserName, model.Password);

                if (userAdded)
                {
                    // get user from username or mobile number
                    var userobj = await UserManager.FindByNameAsync(model.UserName);
                    if(userobj == null)
                    {
                        // check user phone number 
                        var userdetailobj = _homeRepository.UserDetailsfromPhone(model.UserName);
                        if(userdetailobj != null)
                        {
                            userobj = await UserManager.FindByIdAsync(userdetailobj.userid);
                        }
                        else
                        {
                            ModelState.AddModelError("", "Invalid username or password.");
                        }
                    }
                    if (userobj != null)
                    {
                        // var user = await UserManager.FindAsync(model.UserName, model.Password);
                        var user = await UserManager.FindAsync(userobj.UserName, model.Password);
                        if (user != null)
                        {
                            await SignInAsync(userobj, model.RememberMe);
                            return RedirectToAction("Index", "Home");
                            //return RedirectToLocal(returnUrl);
                        }
                        else
                        {
                            ModelState.AddModelError("", "Invalid username or password.");
                        }
                    }
                    else
                    {
                        ModelState.AddModelError("", "Invalid username or password.");
                    }
                }
                else
                {
                    ModelState.AddModelError("", "User does not exist.");
                }
            }


            // If we got this far, something failed, redisplay form
            return View(model);
        }

        //
        // GET: /Account/Register
        [AllowAnonymous]
        public ActionResult Register()
        {
            return View();
        }

        //
        // POST: /Account/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public async Task<ActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = new ApplicationUser() { UserName = model.UserName };
                var result = await UserManager.CreateAsync(user, model.Password);
                if (result.Succeeded)
                {
                    await SignInAsync(user, isPersistent: false);
                    return RedirectToAction("Index", "Home");
                }
                else
                {
                    AddErrors(result);
                }
            }

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        private static Random random = new Random((int)DateTime.Now.Ticks);

        /// <summary>
        /// Generowanie losowego ciągu znaków
        /// </summary>
        /// <param name="size">rozmiar ciągu</param>
        /// <returns></returns>
        private string RandomString(int size)
        {
            StringBuilder builder = new StringBuilder();
            char ch;
            for (int i = 0; i < size; i++)
            {
                ch = Convert.ToChar(Convert.ToInt32(Math.Floor(26 * random.NextDouble() + 65)));
                builder.Append(ch);
            }

            return builder.ToString();
        }

        //
        // GET: /Account/PasswordReminder
        [AllowAnonymous]
        public ActionResult PasswordReminder()
        {
            var temp = ViewBag.EmailChangeMessage;
            return View();
        }


        // POST: /Account/PasswordReminder
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public async Task<ActionResult> PasswordReminder(PasswordReminderViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = _session.Query<Aspnetuserdetails>().FirstOrDefault(x => x.useremail.ToLower() == model.Email.ToLower());
                if (user != null)
                {
                    if (UserManager.HasPassword(user.userid))
                    {
                        try
                        {
                            ApplicationDbContext context = new ApplicationDbContext();
                            UserStore<ApplicationUser> store = new UserStore<ApplicationUser>(context);
                            UserManager = new UserManager<ApplicationUser>(store);
                            String newPassword = RandomString(10);
                            //newPassword = "750427";
                            String hashedNewPassword = UserManager.PasswordHasher.HashPassword(newPassword);
                            ApplicationUser cUser = await store.FindByIdAsync(user.userid);
                            await store.SetPasswordHashAsync(cUser, hashedNewPassword);
                            await store.UpdateAsync(cUser);
                            EmailHelper.SendNewPassword(model.Email, newPassword, rm);
                            TempData["EmailChangeMessage"] = "Wysłano nowe hasło na podany adres email.";

                            // send SMS on user phone number
                            // get user from email
                            var userdetailobj = _homeRepository.UserDetailsfromPhone(user.username);
                            if (userdetailobj != null)
                            {
                                // send SMS on usre configured phone number
                                TwilloSMSService.SendNewPassword(userdetailobj.userphone, newPassword);

                            }
                            return RedirectToAction("Login");
                        }
                        catch (Exception Ex)
                        {

                            throw new Exception(Ex.Message);
                        }
                    }
                }
                else
                {
                    ViewBag.EmailChangeMessage = "Błędny adres email.";
                    return View("PasswordReminder");
                }

            }

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        //
        // POST: /Account/Disassociate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Disassociate(string loginProvider, string providerKey)
        {
            ManageMessageId? message = null;
            IdentityResult result = await UserManager.RemoveLoginAsync(User.Identity.GetUserId(), new UserLoginInfo(loginProvider, providerKey));
            if (result.Succeeded)
            {
                message = ManageMessageId.RemoveLoginSuccess;
            }
            else
            {
                message = ManageMessageId.Error;
            }
            return RedirectToAction("Manage", new { Message = message });
        }

        //
        // GET: /Account/Manage
        public ActionResult Manage(ManageMessageId? message)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            ViewBag.SessionContainer = sessionContainer;

            ViewBag.StatusMessage =
                message == ManageMessageId.ChangePasswordSuccess ? "Twoje hasło zostało zmienione"
                : message == ManageMessageId.SetPasswordSuccess ? "Your password has been set."
                : message == ManageMessageId.RemoveLoginSuccess ? "The external login was removed."
                : message == ManageMessageId.Error ? "An error has occurred."
                : "";

            ViewBag.HasLocalPassword = HasPassword();
            ViewBag.ReturnUrl = Url.Action("Manage");
            return View();
        }

        //
        // POST: /Account/Manage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Manage(ManageUserViewModel model)
        {
            bool hasPassword = HasPassword();
            ViewBag.HasLocalPassword = hasPassword;
            ViewBag.ReturnUrl = Url.Action("Manage");
            if (hasPassword)
            {
                if (ModelState.IsValid)
                {
                    IdentityResult result = await UserManager.ChangePasswordAsync(User.Identity.GetUserId(), model.OldPassword, model.NewPassword);
                    if (result.Succeeded)
                    {
                        return RedirectToAction("Manage", new { Message = ManageMessageId.ChangePasswordSuccess });
                    }
                    else
                    {
                        AddErrors(result);
                    }
                }
            }
            else
            {
                // User does not have a password so remove any validation errors caused by a missing OldPassword field
                ModelState state = ModelState["OldPassword"];
                if (state != null)
                {
                    state.Errors.Clear();
                }

                if (ModelState.IsValid)
                {
                    IdentityResult result = await UserManager.AddPasswordAsync(User.Identity.GetUserId(), model.NewPassword);
                    if (result.Succeeded)
                    {
                        return RedirectToAction("Manage", new { Message = ManageMessageId.SetPasswordSuccess });
                    }
                    else
                    {
                        AddErrors(result);
                    }
                }
            }

            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            ViewBag.SessionContainer = sessionContainer;

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        //
        // POST: /Account/ExternalLogin
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public ActionResult ExternalLogin(string provider, string returnUrl)
        {
            // Request a redirect to the external login provider
            return new ChallengeResult(provider, Url.Action("ExternalLoginCallback", "Account", new { ReturnUrl = returnUrl }));
        }

        //
        // GET: /Account/ExternalLoginCallback
        [AllowAnonymous]
        public async Task<ActionResult> ExternalLoginCallback(string returnUrl)
        {
            try
            {
                ExternalLoginInfo loginInfo = new ExternalLoginInfo();
                loginInfo = await AuthenticationManager.GetExternalLoginInfoAsync();

                // pobranie adrseu email po zalogowaniu
                var identity = AuthenticationManager.GetExternalIdentity(DefaultAuthenticationTypes.ExternalCookie);
                var accessToken = identity.FindFirstValue("FacebookAccessToken");
                var fb = new FacebookClient(accessToken);
                dynamic myInfo = fb.Get("/me?fields=email,first_name,last_name,gender");
                loginInfo.Email = myInfo.email;

                if (loginInfo == null && String.IsNullOrEmpty(loginInfo.Email))
                {
                    return RedirectToAction("Login");
                }

                // Sign in the user with this external login provider if the user already has a login
                var aspnetuser = await _homeRepository.GetUserByEmailAsync(loginInfo.Email);
                var user = await UserManager.FindByNameAsync(aspnetuser.username);
                if (user != null)
                {
                    await SignInAsync(user, isPersistent: false);
                    return RedirectToLocal(returnUrl);
                }
                else
                {
                    // If the user does not have an account, then prompt the user to create an account
                    //ViewBag.ReturnUrl = returnUrl;
                    //ViewBag.LoginProvider = loginInfo.Login.LoginProvider;
                    //return View("ExternalLoginConfirmation", new ExternalLoginConfirmationViewModel { UserName = loginInfo.DefaultUserName });
                    return RedirectToAction("Login", "Account");
                }
            }
            catch (Exception)
            {
                return RedirectToAction("Login", "Account");
            }

        }

        //
        // POST: /Account/LinkLogin
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult LinkLogin(string provider)
        {
            // Request a redirect to the external login provider to link a login for the current user
            return new ChallengeResult(provider, Url.Action("LinkLoginCallback", "Account"), User.Identity.GetUserId());
        }

        //
        // GET: /Account/LinkLoginCallback
        public async Task<ActionResult> LinkLoginCallback()
        {
            var loginInfo = await AuthenticationManager.GetExternalLoginInfoAsync(XsrfKey, User.Identity.GetUserId());
            if (loginInfo == null)
            {
                return RedirectToAction("Manage", new { Message = ManageMessageId.Error });
            }
            var result = await UserManager.AddLoginAsync(User.Identity.GetUserId(), loginInfo.Login);
            if (result.Succeeded)
            {
                return RedirectToAction("Manage");
            }
            return RedirectToAction("Manage", new { Message = ManageMessageId.Error });
        }



        //
        // POST: /Account/ExternalLoginConfirmation
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ExternalLoginConfirmation(ExternalLoginConfirmationViewModel model, string returnUrl)
        {
            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Manage");
            }

            if (ModelState.IsValid)
            {
                // Get the information about the user from the external login provider
                var info = await AuthenticationManager.GetExternalLoginInfoAsync();
                if (info == null)
                {
                    return View("ExternalLoginFailure");
                }
                var user = new ApplicationUser() { UserName = model.UserName };
                var result = await UserManager.CreateAsync(user);
                if (result.Succeeded)
                {
                    result = await UserManager.AddLoginAsync(user.Id, info.Login);
                    if (result.Succeeded)
                    {
                        await SignInAsync(user, isPersistent: false);
                        return RedirectToLocal(returnUrl);
                    }
                }
                AddErrors(result);
            }

            ViewBag.ReturnUrl = returnUrl;
            return View(model);
        }

        //
        // POST: /Account/LogOff
        public ActionResult LogOff()
        {
            Session.Contents.RemoveAll();
            AuthenticationManager.SignOut();
            return RedirectToAction("Index", "Home");
        }

        //
        // GET: /Account/ExternalLoginFailure
        [AllowAnonymous]
        public ActionResult ExternalLoginFailure()
        {
            return View();
        }

        [ChildActionOnly]
        public ActionResult RemoveAccountList()
        {
            var linkedAccounts = UserManager.GetLogins(User.Identity.GetUserId());
            ViewBag.ShowRemoveButton = HasPassword() || linkedAccounts.Count > 1;
            return (ActionResult)PartialView("_RemoveAccountPartial", linkedAccounts);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && UserManager != null)
            {
                UserManager.Dispose();
                UserManager = null;
            }
            base.Dispose(disposing);
        }

        #region Helpers
        // Used for XSRF protection when adding external logins
        private const string XsrfKey = "XsrfId";

        private IAuthenticationManager AuthenticationManager
        {
            get
            {
                return HttpContext.GetOwinContext().Authentication;
            }
        }

        private async Task SignInAsync(ApplicationUser user, bool isPersistent)
        {
            AuthenticationManager.SignOut(DefaultAuthenticationTypes.ExternalCookie);
            var identity = await UserManager.CreateIdentityAsync(user, DefaultAuthenticationTypes.ApplicationCookie);
            AuthenticationManager.SignIn(new AuthenticationProperties() { IsPersistent = isPersistent }, identity);
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error);
            }
        }

        private bool HasPassword()
        {
            var user = UserManager.FindById(User.Identity.GetUserId());
            if (user != null)
            {
                return user.PasswordHash != null;
            }
            return false;
        }

        public enum ManageMessageId
        {
            ChangePasswordSuccess,
            SetPasswordSuccess,
            RemoveLoginSuccess,
            Error
        }

        private ActionResult RedirectToLocal(string returnUrl)
        {
            if (Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            else
            {
                return RedirectToAction("Index", "Home");
            }
        }

        private class ChallengeResult : HttpUnauthorizedResult
        {
            public ChallengeResult(string provider, string redirectUri)
                : this(provider, redirectUri, null)
            {
            }

            public ChallengeResult(string provider, string redirectUri, string userId)
            {
                LoginProvider = provider;
                RedirectUri = redirectUri;
                UserId = userId;
            }

            public string LoginProvider { get; set; }
            public string RedirectUri { get; set; }
            public string UserId { get; set; }

            public override void ExecuteResult(ControllerContext context)
            {
                var properties = new AuthenticationProperties() { RedirectUri = RedirectUri };
                if (UserId != null)
                {
                    properties.Dictionary[XsrfKey] = UserId;
                }
                context.HttpContext.GetOwinContext().Authentication.Challenge(properties, LoginProvider);
            }
        }

        #endregion

        /// <summary>
        /// Ustawienie domyślnego języka na pdostawie wartości z MD
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        [HttpGet]
        public ActionResult Language()
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);

            string loggedUserId = User.Identity.GetUserId();
            string language = CommonHelper.TransformLanguageFromIdToCode(_homeRepository.GetLanguage(sessionContainer));

            ViewBag.SessionContainer = sessionContainer;
            ViewBag.language = language;

            return View();
        }

        /// <summary>
        /// Ustawienie domyślnego języka na podstawie wartości z MD
        /// </summary>
        /// <returns>View</returns>
        [Authorize]
        [HttpPost]
        public ActionResult Language(string languageCode)
        {
            SessionContainer sessionContainer = Session.GetSessionContainer(_homeRepository);
            ViewBag.SessionContainer = sessionContainer;

            var langCookie = new HttpCookie("lang", languageCode) { HttpOnly = true };
            Response.AppendCookie(langCookie);

            // mapowanie i zapis języka w MD
            int languageId = CommonHelper.TransformLanguageFromCodeToId(languageCode);
            _homeRepository.SetLanguage(sessionContainer, languageId);

            return View();
        }

    }
}
