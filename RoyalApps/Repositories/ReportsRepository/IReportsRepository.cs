using Microsoft.Xrm.Sdk.Metadata;
using RoyalApps.Models;
using RoyalApps.ViewModels.ReportsViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xrm;

namespace RoyalApps.Repostories
{
    public interface IReportsRepository
    {
        IList<Incident> Failures(SessionContainer sessionContainer);
        Incident FailureDetails(Guid incidentId, SessionContainer sessionContainer);
        bool SendReportToMD(string title, string description, SessionContainer sessionContainer);
        bool FailureSave(FailuresViewModel ad, SessionContainer sessionContainer);
        Subject GetSubject(string title);
        bool FailureEdit(FailuresViewModel failure, SessionContainer sessionContainer);
        OptionSetMetadata RetrieveOptionSet(string entityName, string attributeName);
        void RegistrationShowFailureToMD(SessionContainer sessionContainer, Incident failure);
        void RegistrationPrintFailureMD(SessionContainer sessionContainer, Incident failure);
    }
}