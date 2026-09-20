using RoyalApps.Areas.api.Consts;
using System;

namespace RoyalApps.Areas.API.Models
{
    /// <summary>
    /// Board member
    /// </summary>
    public class BoardMember
    {
        /// <summary>
        /// Position
        /// </summary>
        public string Position { get; set; }

        /// <summary>
        /// Name and lastname
        /// </summary>
        public string FullName { get; set; }

        /// <summary>
        /// Phone
        /// </summary>
        public string Phone { get; set; }

        /// <summary>
        /// Email
        /// </summary>
        public string Email { get; set; }
    }

    /// <summary>
    /// Register report
    /// </summary>
    public class RegisterReport
    {
        /// <summary>
        /// Subject id
        /// </summary>
        public Guid SubjectId { get; set; }

        /// <summary>
        /// Title
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Description
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Photo
        /// </summary>
        public string Photo { get; set; }

        /// <summary>
        /// Check if model is valid
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public static string IsValid(RegisterReport model)
        {
            if (model == null)
            {
                return CommonConsts.E502;
            }

            if (string.IsNullOrEmpty(model.Title))
            {
                return CommonConsts.E299;
            }

            if (string.IsNullOrEmpty(model.Description))
            {
                return CommonConsts.E300;
            }

            if (model.SubjectId == Guid.Empty)
            {
                return CommonConsts.E301;
            }

            return string.Empty;
        }
    }

    /// <summary>
    /// Failures report
    /// </summary>
    public class FailureReports
    {
        /// <summary>
        /// Record identifier
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Title
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Create date
        /// </summary>
        public DateTime? CreateDate { get; set; }

        /// <summary>
        /// Status code
        /// </summary>
        public string StatusCode { get; set; }

        /// <summary>
        /// Priority
        /// </summary>
        public string Priority { get; set; }

        /// <summary>
        /// Ticket
        /// </summary>
        public string Ticket { get; set; }

        /// <summary>
        /// Description
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// PhotoUrl
        /// </summary>
        public string PhotoUrl { get; set; }

    }

    /// <summary>
    /// Community announcement
    /// </summary>
    public class CommunityAnnouncement
    {
        /// <summary>
        /// Number
        /// </summary>
        public int Number { get; set; }

        /// <summary>
        /// Name
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Create date
        /// </summary>
        public DateTime? CreateDate { get; set; }

        /// <summary>
        /// Valid until date
        /// </summary>
        public DateTime? ValidUntil { get; set; }

        /// <summary>
        /// Comunity
        /// </summary>
        public string Community { get; set; }

        /// <summary>
        /// MessageBody
        /// </summary>
        public string MessageBody { get; set; }
    }

    public class CommunityModel
    {
        public string name { get; set; }
        public string address { get; set; }
        public string nr { get; set; }
        public string city { get; set; }
        public string postalCode { get; set; }
        public string postalCodeId { get; set; }
        public string region { get; set; }
        public string country { get; set; }
        public string countryid { get; set; }
        public string phone { get; set; }
        public string email { get; set; }
        public string contact { get; set; }
        public string skype { get; set; }
        public string accountant { get; set; }
        public string phoneNr { get; set; }
    }

    public class CommunityInfoModel
    {
        public int numberBuildings { get; set; }
        public int numberDwellings { get; set; }
        public int numberDwellingsCommercial { get; set; }
        public int numberCellars { get; set; }
        public int numberBuildingGarages { get; set; }
        public int numberExternalGarages { get; set; }
        public int parkingSpaceBuilding { get; set; }
        public int exterlnalSpaveGarages { get; set; }
        public int sumTenants { get; set; }
        public int sumRenter { get; set; }
        public decimal? managedSurface { get; set; }
    }

    public class CommunityFinancialModel
    {
        public decimal? pricem2 { get; set; }
        public decimal? pricem2Commercial { get; set; }
        public decimal? centralHeating { get; set; }
        public decimal? maintenanceCleanliness { get; set; }
        public decimal? modernizationWorks { get; set; }
        public decimal? administration { get; set; }
        public decimal? protection { get; set; }
        public decimal? buildingInsurance { get; set; }
        public decimal? repairsAndMaintenance { get; set; }
        public decimal? taxesAndPublicFees { get; set; }
        public decimal? repairFundParking { get; set; }
        public decimal? repairFundGarage { get; set; }
        public decimal? pricem3WastewaterDischarged { get; set; }
        public decimal? average3HotWater { get; set; }
        public decimal? waterHeating { get; set; }
        public decimal? electricity { get; set; }
        public decimal? priceGarbageDisposal { get; set; }
        public decimal? priceGarbageCommercialDisposal { get; set; }
        public decimal? priceRentGarage { get; set; }
        public decimal? priceRentGarageOutside { get; set; }
        public decimal? priceParkingSpace { get; set; }
        public decimal? priceParkingSpaceOutside { get; set; }
        public decimal? pricem2Basement { get; set; }
        public decimal? priceRentingBasement { get; set; }
        public decimal? repairFund { get; set; }
        public decimal? pricem3WasteWater { get; set; }
        public double? average3WaterPerCapita { get; set;}
        public decimal? monthlySalaryBoard { get; set; }
    }

    public class CommunityMemberModel
    {
        public string name { get; set; }
        public string lastName { get; set; }
        public string street { get; set; }
        public string building { get; set; }
        public string local { get; set; }
        public string postalCode { get; set; }
        public string city { get; set; }
    }

    public class CommunityManagmentModel
    {
        public string title { get; set; }
        public string name { get; set; }
        public string lastName { get; set; }
        public string phone { get; set; }
        public string email { get; set; }
    }

    public class CommunityResponseMessage<X, Y>
    {
        public string status { get; set; }
        public X messages { get; set; }
        public Y data { get; set; }
    }
}