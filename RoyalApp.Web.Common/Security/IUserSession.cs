using System;
using System.Collections.Generic;

namespace RoyalApps.Web.Common.Security
{
    public interface IUserSession
    {
        int UserId { get; }
        string Login { get; }
    }
}