using RoyalApps.Repostories;
using RoyalApps.ViewModels.HomeViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using PagedList;
using RoyalApps.Models;
using RoyalApps.Model;
using System.Data.SqlClient;
using System.Configuration;


namespace RoyalApps.Repositories
{
    public class UserCheckRepo 
    {
        public void SyncName(IHomeRepository _homeRepository, SessionContainer sessionContainer)
        {
            var viewModel = new HomeViewModel(_homeRepository);
            var LocalDB = _homeRepository.LoggedUserDetails(sessionContainer.UserDetails.userid);
            viewModel.AccountInformations = _homeRepository.GetContact(sessionContainer);

            var modelMD = viewModel.AccountInformations.FirstOrDefault();

            if (LocalDB.username != modelMD.FirstName || LocalDB.usersurname != modelMD.LastName || LocalDB.useremail != modelMD.EMailAddress1)
            {
                LocalDB.username = modelMD.FirstName;
                LocalDB.usersurname = modelMD.LastName;
                LocalDB.useremail = modelMD.EMailAddress1;
                try
                {
                    string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
                    using (SqlConnection conn =
                        new SqlConnection(connectionString))
                    {
                        conn.Open();
                        using (SqlCommand cmd =
                            new SqlCommand("UPDATE AspNetUserDetails SET UserName=@UserName, UserSurname=@UserSurname, UserEmail=@UserEmail" +
                                " WHERE UserId=@UserId", conn))
                        {
                            cmd.Parameters.AddWithValue("@UserId", LocalDB.userid);
                            cmd.Parameters.AddWithValue("@UserName", LocalDB.username);
                            cmd.Parameters.AddWithValue("@UserSurname", LocalDB.usersurname);
                            cmd.Parameters.AddWithValue("@UserEmail", LocalDB.useremail);
                            var dosomething = cmd.ExecuteNonQuery();

                        }
                    }
                }
                catch (SqlException ex)
                { }
            }
        }
    }
}