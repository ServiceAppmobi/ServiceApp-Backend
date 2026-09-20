using RoyalApps.Models;
using RoyalApps.ViewModels.CorrespondenceViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xrm;

namespace RoyalApps.Repostories
{
    public interface ICorrespondenceRepository
    {
        IList<Email> CorrespondenceEmail(SessionContainer sessionContainer);
        Email CorrespondenceEmailDetails(Guid id, SessionContainer sessionContainer);
        bool EmailSand(EmailViewModel email, SessionContainer sessionContainer);
        void RegistrationShowEMailToMD(SessionContainer sessionContainer, Email email);
        void RegistrationPrintEmailMD(SessionContainer sessionContainer, Email email);
    }
}