using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
namespace ServiceApp.MobileApi;
// Stage 5C (part 1): legacy Community (12), Finance (7) and RealEstate (4)
// controllers, identical routes/JSON/error codes. Data: Dataverse
// (MicrosoftDynamicsCRM) + SQL AspNetUserDetails (DefaultConnection) for
// LoggedUserDetails, exactly as legacy. No secret values in code.
// Legacy ApiControllerBase is a broken symlink on GitHub, so CheckIsAdmin /
// GetUserPackageNarrow / TokenIsValid are reconstructed (see
// docs/API-CONTRACT.md stage 5C): admin = CRM account type PropertyManager
// (100000000) or matching token claim; old-style actions keep the
// {status,messages,data} envelope and return 204 when the token is invalid
// (legacy returned a null HttpResponseMessage), except Community which also
// carries the class-level [ApiAuthorize] (401 code 501).

public record UserDetailsRow(string UserId, string? UserIdCrm, string? UserCommunityId,
    string? StripeCustomerId, string? StripeSubscriptionId, string? Email);
public interface IUserDetailsRepository
{
    Task<UserDetailsRow?> ByUserIdAsync(string userId);
}
// Legacy HomeApiRepository.LoggedUserDetails: AspNetUserDetails by UserId
// (columns from AspNetUserDetailsMap). Falls back to the account repository
// (in-memory dev/test) when SQL is not configured.
public class SqlUserDetailsRepository : IUserDetailsRepository
{
    private readonly SqlConnectionFactory _sql;
    private readonly IMobileAccountRepository _accounts;
    public SqlUserDetailsRepository(SqlConnectionFactory sql, IMobileAccountRepository accounts)
    { _sql = sql; _accounts = accounts; }
    public async Task<UserDetailsRow?> ByUserIdAsync(string userId)
    {
        if (!_sql.IsConfigured)
        {
            var u = await _accounts.FindByIdAsync(userId);
            return u == null ? null : new UserDetailsRow(u.UserId, u.UserIdCrm, null, null, null, u.Email);
        }
        await using var conn = _sql.Create(); await conn.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT TOP 1 UserId,UserIdCrm,UserCommunityId,StripeCustomerId,StripeSubscriptionId,UserEmail " +
            "FROM dbo.AspNetUserDetails WHERE UserId=@v", conn);
        cmd.Parameters.AddWithValue("@v", userId);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        string? S(string n) => r[n] is DBNull ? null : r[n]?.ToString();
        return new UserDetailsRow(S("UserId") ?? userId, S("UserIdCrm"), S("UserCommunityId"),
            S("StripeCustomerId"), S("StripeSubscriptionId"), S("UserEmail"));
    }
}

public record BoardMemberRow(string? FullName, string? Phone, string? Email);
public record AccountantRow(string? FirstName, string? LastName, string? Phone);
public record CommunityAccountRow(JsonObject Community, JsonObject Info, JsonObject Finance,
    bool ShowSurname, bool ShowEmail, bool ShowPhone, List<Guid> BoardIds);
public record RegisterFailureRequest(Guid SubjectId, string? Title, string? Description, string? Photo)
{
    public static RegisterFailureRequest Parse(JsonElement b) => new(
        JsonIn.GuidProp(b, "subjectId") ?? Guid.Empty, JsonIn.S(b, "title"),
        JsonIn.S(b, "description"), JsonIn.S(b, "photo"));
    // Legacy RegisterReport.IsValid (codes 502/299/300/301).
    public string? Validate() => string.IsNullOrEmpty(Title) ? "299"
        : string.IsNullOrEmpty(Description) ? "300"
        : SubjectId == Guid.Empty ? "301" : null;
}
public record ListParameter(Guid SelectedCommunityId, bool SwitchAdmin, int? Page)
{
    public static ListParameter Parse(JsonElement? b) => b == null
        ? new(Guid.Empty, false, null)
        : new(JsonIn.GuidProp(b.Value, "selectedCommunityId") ?? Guid.Empty,
            JsonIn.B(b.Value, "switchAdmin") ?? false, JsonIn.I(b.Value, "page"));
}
public static class LegacyMap
{
    // Legacy MapHelper values, verbatim (Polish labels apps display).
    public static int RentPaymentDays(int v) => v switch
    { 100000000 => 2, 100000001 => 5, 100000002 => 7, 100000003 => 10,
      100000004 => 14, 100000005 => 21, 100000006 => 25, 100000007 => 30, _ => 0 };
    public static string LocalStatus(int v) => v switch
    { 100000000 => "Wolne", 100000001 => "Zarezerwowane", 100000002 => "Wynajete", _ => "" };
    public static string LegalStatus(int v) => v switch
    { 100000000 => "Nie wykupione", 100000001 => "Wykupione", _ => "" };
    public static string PaymentType(int v) => v switch
    { 100000000 => "Portal", 100000001 => "Przelew bankowy", 100000002 => "Gotówka", _ => "" };
    public static string AccountTypeName(int v) => v switch
    { 100000000 => "Faktura", 100000001 => "Rachunek", 100000002 => "Paragon", _ => "" };
    public static string StatusPay(int v) => v switch
    { 100000000 => "Zapłacone", 100000001 => "Niezapłacone", _ => "" };
    public static string BoardPosition(string? culture) =>
        (culture ?? "").StartsWith("pl", StringComparison.OrdinalIgnoreCase)
            ? "Członek zarządu" : "Board member";
    // Legacy GetRentBalance: string.Format("{0:N2} {1}", amount, Currency).
    public static string Money(decimal? amount, string? currency, string? culture)
    {
        CultureInfo ci;
        try { ci = CultureInfo.GetCultureInfo(culture ?? "en-US"); }
        catch { ci = CultureInfo.InvariantCulture; }
        return string.Format(ci, "{0:N2} {1}", amount ?? 0m, currency ?? "");
    }
    public static JsonNode? Date(DateTime? d) => d == null ? null
        : JsonValue.Create(DateTime.SpecifyKind(d.Value, DateTimeKind.Utc));
}

public interface ICommunityFinanceRepository
{
    Task<bool> IsCommunityMemberAsync(Guid contactId);
    Task<bool> IsAdminAsync(Guid contactId);
    Task<bool> IsServiceProviderAsync(Guid contactId);
    Task<JsonObject?> ContactDetailsAsync(Guid contactId);
    Task<List<BoardMemberRow>> BoardMembersAsync(Guid contactId);
    Task<List<JsonObject>> AnnouncementsAsync(Guid contactId);
    Task<List<JsonObject>> FailureReportsAsync(Guid contactId);
    Task<Guid?> RegisterFailureReportAsync(Guid contactId, RegisterFailureRequest r);
    Task SavePhotoAsync(Guid incidentId, string base64Photo);
    Task<CommunityAccountRow?> CommunityAccountAsync(Guid communityId);
    Task<AccountantRow?> AccountantAsync(Guid communityId);
    Task<List<JsonObject>> CommunityMembersAsync(Guid communityId);
    Task<List<JsonObject>> CommunityManagementAsync(CommunityAccountRow community);
    Task<string?> AddAdvanceAsync(string apartmentId, decimal amount, string note);
    Task<decimal> RentBalanceAsync(Guid contactId);
    Task<List<JsonObject>> RentsAsync(Guid contactId);
    Task<List<JsonObject>> PaidRentsAsync(Guid contactId);
    Task<List<JsonObject>> IncomesAsync(Guid communityId, DateTime sinceUtc);
    Task<List<JsonObject>> BillsAsync(Guid communityId, DateTime sinceUtc);
    Task<List<JsonObject>> InvoicesAsync(Guid communityId, DateTime sinceUtc);
    Task<List<JsonObject>> ProfitsAsync(Guid communityId, DateTime sinceUtc);
    Task<List<JsonObject>> LocalsAsync(Guid contactId, bool isAdmin);
    Task<List<JsonObject>> BasementsAsync(Guid contactId, bool isAdmin, Guid communityId);
    Task<List<JsonObject>> ParkingsAsync(Guid contactId, bool isAdmin, Guid communityId);
    // Payment/Checkout helpers (same CRM stores).
    Task<string?> ContactCountryNameAsync(Guid contactId);
    Task<string?> OrderCountryNameAsync(Guid providerContactId, Guid orderId);
    Task CreateInvoiceAsync(Guid userContactId, decimal amount, string? currency, Guid orderId);
}

public class DataverseCommunityFinanceRepository : ICommunityFinanceRepository
{
    private readonly DataverseClientFactory _f;
    public DataverseCommunityFinanceRepository(DataverseClientFactory f) => _f = f;
    private Microsoft.PowerPlatform.Dataverse.Client.ServiceClient Svc => _f.Client;
    private static string? S(Entity e, string a) => e.GetAttributeValue<string>(a);
    private static EntityReference? R(Entity e, string a) => e.GetAttributeValue<EntityReference>(a);
    private static int? O(Entity e, string a) => e.GetAttributeValue<OptionSetValue>(a)?.Value;
    private static bool? Bl(Entity e, string a) => e.GetAttributeValue<bool?>(a);
    private static int Int(Entity e, string a) => e.GetAttributeValue<int?>(a) ?? 0;
    private static decimal? Dec(Entity e, string a) =>
        e.GetAttributeValue<Money>(a)?.Value ?? e.GetAttributeValue<decimal?>(a)
        ?? (e.GetAttributeValue<double?>(a) is double d ? (decimal)d : null);
    private static string? Fmt(Entity e, string a) =>
        e.FormattedValues.TryGetValue(a, out var v) ? v : null;
    private async Task<List<Entity>> QueryAsync(string entity, string[] cols,
        Action<QueryExpression>? configure = null)
    {
        var q = new QueryExpression(entity) { ColumnSet = new ColumnSet(cols) };
        configure?.Invoke(q);
        q.PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 };
        var all = new List<Entity>();
        while (true)
        {
            var res = await Svc.RetrieveMultipleAsync(q);
            all.AddRange(res.Entities);
            if (!res.MoreRecords) return all;
            q.PageInfo.PageNumber++; q.PageInfo.PagingCookie = res.PagingCookie;
        }
    }
    private async Task<Entity?> OneAsync(string entity, string[] cols, Action<QueryExpression> configure) =>
        (await QueryAsync(entity, cols, q => { configure(q); q.TopCount = 1; })).FirstOrDefault();
    private Task<Entity?> ContactAsync(Guid id, params string[] cols) => OneAsync("contact", cols,
        q => q.Criteria.AddCondition("contactid", ConditionOperator.Equal, id));
    private async Task<Guid?> CommunityIdOfContactAsync(Guid contactId)
    {
        var c = await ContactAsync(contactId, "parentcustomerid");
        return R(c ?? new Entity("contact"), "parentcustomerid")?.Id;
    }
    public async Task<bool> IsCommunityMemberAsync(Guid contactId) =>
        await CommunityIdOfContactAsync(contactId) != null;
    public async Task<bool> IsAdminAsync(Guid contactId)
    {
        var c = await ContactAsync(contactId, "new_stanowisko");
        return c != null && O(c, "new_stanowisko") == 100000000; // AccountType.PropertyManager
    }
    public async Task<bool> IsServiceProviderAsync(Guid contactId)
    {
        var c = await ContactAsync(contactId, "new_stanowisko");
        return c != null && O(c, "new_stanowisko") == 100000006; // AccountType.ServiceProvider
    }
    private static readonly string[] AccountCols = {
        "name","address1_line1","new_numerbudynku","address1_city","new_kodpocztowy",
        "address1_stateorprovince","address1_country","address1_addressid","new_telefonkomrkowy",
        "emailaddress1","ownerid","primarycontactid","new_numerskype",
        "new_iloscbudynkow","new_ilosclokali","new_iloscilokalikomercyjnych","new_iloscpiwnic",
        "new_iloscgarazywbudynku","new_iloscgarazyzewnetrznych","new_iloscmiejscparkingowych",
        "new_iloscmiejscparkingowychzewnetrznych","new_iloscnajemcow","new_ilosclokatorow",
        "new_sumazarzadcanychpowierzchni",
        "new_cenam2lokalu","new_cenam2lokalukomercyjnego","new_centralneogrzewanie",
        "new_utrzymanieczystoci","new_pracemodernizacyjne","new_administrowanie","new_ochrona",
        "new_ubezpieczeniebudynku","new_naprawyikonserwacja","new_podatkiiopatypubliczne",
        "new_funduszremontowyparking","new_funduszremontowygara","new_cenam3odprowadzonychsciekow",
        "new_sredniezuyciem3cieplejwodynamieszkaca","new_podgrzaniewody","new_energiaelektryczna",
        "new_wywoznieczystosci","new_cenawywozunieczystosciwlokalukomercyjnym",
        "new_cenawynajeciagarazuwbudynku","new_cenawynajeciagarazuwolnostojacego",
        "new_cenawynajeciamiejscaparkingowegowbudynku","new_cenawynajeciamiejscaparkingowegozewnetrzn",
        "new_cenam2piwnicy","new_cenawynajmupiwnicy","new_funduszremontowy","new_cenam3zuzytejwody",
        "new_sredniezuzyciem3wodynamieszkanca","new_wynagrodzeniemiesiecznedlazarzadu",
        "new_udostpninazwiska","new_udostpniemail","new_udostpnitelefon",
        "new_iczlonekzarzadu","new_iiczonekzarzdu","new_iiiczonekzarzdu","new_ivczonekzarzdu",
        "new_vczonekzarzdu","new_viczonekzarzdu","new_viiczonekzarzdu","new_viiiczonekzarzdu",
        "new_ixczonekzarzdu" };
    private static readonly string[] BoardCols = {
        "new_iczlonekzarzadu","new_iiczonekzarzdu","new_iiiczonekzarzdu","new_ivczonekzarzdu",
        "new_vczonekzarzdu","new_viczonekzarzdu","new_viiczonekzarzdu","new_viiiczonekzarzdu",
        "new_ixczonekzarzdu" };
    private async Task<Entity?> AccountAsync(Guid id) => id == Guid.Empty ? null
        : await OneAsync("account", AccountCols,
            q => q.Criteria.AddCondition("accountid", ConditionOperator.Equal, id));
    public async Task<AccountantRow?> AccountantAsync(Guid communityId)
    {
        var rows = await QueryAsync("new_ksiegowy",
            new[] { "new_imie", "new_name", "new_telefonkomorkowy" }, q =>
            {
                var or = new FilterExpression(LogicalOperator.Or);
                foreach (var a in new[] { "new_wspolnota1","new_wspolnota2","new_wspolnota3",
                    "new_wspolnota4","new_wspolnota5" })
                    or.AddCondition(a, ConditionOperator.Equal, communityId);
                q.Criteria.AddFilter(or);
            });
        var e = rows.FirstOrDefault();
        return e == null ? null : new AccountantRow(S(e, "new_imie"), S(e, "new_name"),
            S(e, "new_telefonkomorkowy"));
    }
    public async Task<JsonObject?> ContactDetailsAsync(Guid contactId)
    {
        var communityId = await CommunityIdOfContactAsync(contactId);
        if (communityId == null) return null;
        var a = await AccountAsync(communityId.Value);
        if (a == null) return null;
        var accountant = await AccountantAsync(a.Id);
        // Legacy CommunityModel shape; nr=address is a legacy bug, kept.
        return new JsonObject
        {
            ["name"] = S(a, "name"), ["address"] = S(a, "address1_line1"),
            ["nr"] = S(a, "address1_line1"), ["city"] = S(a, "address1_city"),
            ["postalCode"] = R(a, "new_kodpocztowy")?.Name,
            ["postalCodeId"] = R(a, "new_kodpocztowy")?.Id.ToString(),
            ["region"] = S(a, "address1_stateorprovince"), ["country"] = S(a, "address1_country"),
            ["countryid"] = a.GetAttributeValue<Guid?>("address1_addressid")?.ToString(),
            ["phone"] = S(a, "new_telefonkomrkowy"), ["email"] = S(a, "emailaddress1"),
            ["contact"] = R(a, "primarycontactid")?.Name, ["skype"] = S(a, "new_numerskype"),
            ["accountant"] = accountant == null ? null
                : $"{accountant.FirstName} {accountant.LastName}",
            ["phoneNr"] = accountant?.Phone,
        };
    }
    private async Task<List<Entity>> BoardContactsAsync(Entity account)
    {
        var ids = BoardCols.Select(c => R(account, c)?.Id)
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
        if (ids.Count == 0) return new();
        return await QueryAsync("contact",
            new[] { "firstname", "lastname", "emailaddress1", "mobilephone" },
            q => q.Criteria.AddCondition("contactid", ConditionOperator.In,
                ids.Select(x => (object)x).ToArray()));
    }
    public async Task<List<BoardMemberRow>> BoardMembersAsync(Guid contactId)
    {
        var communityId = await CommunityIdOfContactAsync(contactId);
        if (communityId == null) return new();
        var a = await AccountAsync(communityId.Value);
        if (a == null) return new();
        var showSurname = Bl(a, "new_udostpninazwiska") ?? false;
        var showEmail = Bl(a, "new_udostpniemail") ?? false;
        var showPhone = Bl(a, "new_udostpnitelefon") ?? false;
        return (await BoardContactsAsync(a)).Select(c => new BoardMemberRow(
            $"{S(c, "firstname")}{(showSurname && S(c, "lastname") != null ? " " + S(c, "lastname") : "")}",
            showPhone ? S(c, "mobilephone") : null,
            showEmail ? S(c, "emailaddress1") : null)).ToList();
    }
    public async Task<List<JsonObject>> AnnouncementsAsync(Guid contactId)
    {
        var communityId = await CommunityIdOfContactAsync(contactId) ?? Guid.Empty;
        var rows = await QueryAsync("new_ogoszenia",
            new[] { "new_name", "createdon", "new_obowiazujedo", "new_klient", "new_treogloszenia2" },
            q => { q.Criteria.AddCondition("new_klient", ConditionOperator.Equal, communityId);
                   q.AddOrder("createdon", OrderType.Descending); });
        return rows.Select((e, i) => new JsonObject
        {
            ["number"] = i + 1, ["name"] = S(e, "new_name"),
            ["createDate"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon")),
            ["validUntil"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("new_obowiazujedo")),
            ["community"] = R(e, "new_klient")?.Name,
            ["messageBody"] = S(e, "new_treogloszenia2"),
        }).ToList();
    }
    public async Task<List<JsonObject>> FailureReportsAsync(Guid contactId)
    {
        var rows = await QueryAsync("incident",
            new[] { "title", "createdon", "statuscode", "prioritycode", "description", "ticketnumber" },
            q => { q.Criteria.AddCondition("new_kontakt", ConditionOperator.Equal, contactId);
                   q.AddOrder("createdon", OrderType.Descending); });
        return rows.Select(e => new JsonObject
        {
            ["id"] = e.Id.ToString(), ["title"] = S(e, "title"),
            ["createDate"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon")),
            ["statusCode"] = Fmt(e, "statuscode"),
            ["priority"] = O(e, "prioritycode") == null ? null : Fmt(e, "prioritycode"),
            ["ticket"] = S(e, "ticketnumber"), ["description"] = S(e, "description"),
            ["photoUrl"] = null,
        }).ToList();
    }
    public async Task<Guid?> RegisterFailureReportAsync(Guid contactId, RegisterFailureRequest r)
    {
        var communityId = await CommunityIdOfContactAsync(contactId);
        if (communityId == null) return null;
        var e = new Entity("incident")
        {
            ["title"] = r.Title, ["description"] = r.Description,
            ["primarycontactid"] = new EntityReference("contact", contactId),
            ["new_kontakt"] = new EntityReference("contact", contactId),
            ["customerid"] = new EntityReference("account", communityId.Value),
            ["subjectid"] = new EntityReference("subject", r.SubjectId),
        };
        return await Svc.CreateAsync(e);
    }
    public async Task SavePhotoAsync(Guid incidentId, string base64Photo)
    {
        // Legacy SavePhotos source is in the broken-symlink base class;
        // annotations store base64 in documentbody (as GetPhotos reads).
        var e = new Entity("annotation")
        {
            ["objectid"] = new EntityReference("incident", incidentId),
            ["objecttypecode"] = "incident", ["documentbody"] = base64Photo,
            ["filename"] = "photo.jpg", ["mimetype"] = "image/jpeg",
        };
        await Svc.CreateAsync(e);
    }
    public async Task<CommunityAccountRow?> CommunityAccountAsync(Guid communityId)
    {
        var a = await AccountAsync(communityId);
        if (a == null) return null;
        var accountant = await AccountantAsync(a.Id);
        var community = new JsonObject
        {
            ["name"] = S(a, "name"), ["address"] = S(a, "address1_line1"),
            ["nr"] = R(a, "new_numerbudynku")?.Name, ["city"] = S(a, "address1_city"),
            ["postalCode"] = R(a, "new_kodpocztowy")?.Name, ["postalCodeId"] = null,
            ["region"] = S(a, "address1_stateorprovince"), ["country"] = S(a, "address1_country"),
            ["countryid"] = null, ["phone"] = S(a, "new_telefonkomrkowy"),
            ["email"] = S(a, "emailaddress1"), ["contact"] = R(a, "ownerid")?.Name,
            ["skype"] = S(a, "new_numerskype"),
            ["accountant"] = accountant == null ? null
                : $"{accountant.FirstName} {accountant.LastName}",
            ["phoneNr"] = accountant?.Phone,
        };
        var info = new JsonObject
        {
            ["numberBuildings"] = Int(a, "new_iloscbudynkow"),
            ["numberDwellings"] = Int(a, "new_ilosclokali"),
            ["numberDwellingsCommercial"] = Int(a, "new_iloscilokalikomercyjnych"),
            ["numberCellars"] = Int(a, "new_iloscpiwnic"),
            ["numberBuildingGarages"] = Int(a, "new_iloscgarazywbudynku"),
            ["numberExternalGarages"] = Int(a, "new_iloscgarazyzewnetrznych"),
            ["parkingSpaceBuilding"] = Int(a, "new_iloscmiejscparkingowych"),
            ["exterlnalSpaveGarages"] = Int(a, "new_iloscmiejscparkingowychzewnetrznych"),
            ["sumTenants"] = Int(a, "new_iloscnajemcow"),
            ["sumRenter"] = Int(a, "new_ilosclokatorow"),
            ["managedSurface"] = Dec(a, "new_sumazarzadcanychpowierzchni") ?? 0m,
        };
        decimal F(string attr) => Dec(a, attr) ?? 0m;
        var finance = new JsonObject
        {
            ["pricem2"] = F("new_cenam2lokalu"),
            ["pricem2Commercial"] = F("new_cenam2lokalukomercyjnego"),
            ["centralHeating"] = F("new_centralneogrzewanie"),
            ["maintenanceCleanliness"] = F("new_utrzymanieczystoci"),
            ["modernizationWorks"] = F("new_pracemodernizacyjne"),
            ["administration"] = F("new_administrowanie"), ["protection"] = F("new_ochrona"),
            ["buildingInsurance"] = F("new_ubezpieczeniebudynku"),
            ["repairsAndMaintenance"] = F("new_naprawyikonserwacja"),
            ["taxesAndPublicFees"] = F("new_podatkiiopatypubliczne"),
            ["repairFundParking"] = F("new_funduszremontowyparking"),
            ["repairFundGarage"] = F("new_funduszremontowygara"),
            ["pricem3WastewaterDischarged"] = F("new_cenam3odprowadzonychsciekow"),
            ["average3HotWater"] = F("new_sredniezuyciem3cieplejwodynamieszkaca"),
            ["waterHeating"] = F("new_podgrzaniewody"),
            ["electricity"] = F("new_energiaelektryczna"),
            ["priceGarbageDisposal"] = F("new_wywoznieczystosci"),
            ["priceGarbageCommercialDisposal"] = F("new_cenawywozunieczystosciwlokalukomercyjnym"),
            ["priceRentGarage"] = F("new_cenawynajeciagarazuwbudynku"),
            ["priceRentGarageOutside"] = F("new_cenawynajeciagarazuwolnostojacego"),
            ["priceParkingSpace"] = F("new_cenawynajeciamiejscaparkingowegowbudynku"),
            ["priceParkingSpaceOutside"] = F("new_cenawynajeciamiejscaparkingowegozewnetrzn"),
            ["pricem2Basement"] = F("new_cenam2piwnicy"),
            ["priceRentingBasement"] = F("new_cenawynajmupiwnicy"),
            ["repairFund"] = F("new_funduszremontowy"),
            ["pricem3WasteWater"] = F("new_cenam3zuzytejwody"),
            ["average3WaterPerCapita"] = a.GetAttributeValue<double?>("new_sredniezuzyciem3wodynamieszkanca")
                ?? (double)F("new_sredniezuzyciem3wodynamieszkanca"),
            ["monthlySalaryBoard"] = F("new_wynagrodzeniemiesiecznedlazarzadu"),
        };
        return new CommunityAccountRow(community, info, finance,
            Bl(a, "new_udostpninazwiska") ?? false, Bl(a, "new_udostpniemail") ?? false,
            Bl(a, "new_udostpnitelefon") ?? false,
            BoardCols.Select(c => R(a, c)?.Id).Where(x => x.HasValue).Select(x => x!.Value).ToList());
    }
    public async Task<List<JsonObject>> CommunityMembersAsync(Guid communityId)
    {
        var rows = await QueryAsync("contact",
            new[] { "firstname","lastname","new_ulica","new_budynek1","new_lokal",
                "new_kodpocztowy","new_miejscowosc" }, q =>
            {
                q.Criteria.AddCondition("statuscode", ConditionOperator.Equal, 1);
                q.Criteria.AddCondition("new_wsplnota1", ConditionOperator.Equal, communityId);
                q.AddOrder("firstname", OrderType.Ascending);
            });
        return rows.Select(e => new JsonObject
        {
            ["name"] = S(e, "firstname") ?? "", ["lastName"] = S(e, "lastname") ?? "",
            ["street"] = R(e, "new_ulica")?.Name ?? "",
            ["building"] = R(e, "new_budynek1")?.Name ?? "",
            ["local"] = R(e, "new_lokal")?.Name ?? "",
            ["postalCode"] = R(e, "new_kodpocztowy")?.Name ?? "",
            ["city"] = R(e, "new_miejscowosc")?.Name ?? "",
        }).ToList();
    }
    public async Task<List<JsonObject>> CommunityManagementAsync(CommunityAccountRow community)
    {
        if (community.BoardIds.Count == 0) return new();
        var rows = await QueryAsync("contact",
            new[] { "firstname", "lastname", "emailaddress1", "mobilephone" },
            q => q.Criteria.AddCondition("contactid", ConditionOperator.In,
                community.BoardIds.Distinct().Select(x => (object)x).ToArray()));
        // Legacy CommunityManagmentModel order: title,name,lastName,phone,email;
        // title is set by the endpoint (resource string).
        return rows.Select(e => new JsonObject
        {
            ["title"] = null,
            ["name"] = community.ShowSurname ? S(e, "firstname") : "",
            ["lastName"] = community.ShowSurname ? S(e, "lastname") : "",
            ["phone"] = community.ShowPhone ? S(e, "mobilephone") : "",
            ["email"] = community.ShowEmail ? S(e, "emailaddress1") : "",
        }).ToList();
    }
    public async Task<string?> AddAdvanceAsync(string apartmentId, decimal amount, string note)
    {
        if (!Guid.TryParse(apartmentId, out var id)) return "552";
        var apartment = await OneAsync("new_lokal",
            new[] { "new_wsplnota", "new_najemca1", "new_wasciciel", "new_wlasciciel2" },
            q => q.Criteria.AddCondition("new_lokalid", ConditionOperator.Equal, id));
        if (apartment == null) return "552";
        var accountId = R(apartment, "new_wsplnota")?.Id;
        if (accountId == null || await AccountAsync(accountId.Value) == null) return "524";
        var advance = new Entity("new_czynsz")
        {
            ["new_wystawcadokumentu"] = new EntityReference("account", accountId.Value),
            ["new_lokal1"] = new EntityReference("new_lokal", id),
            ["new_sumalaczna"] = new Money(amount),
        };
        if (R(apartment, "new_najemca1") is { } tenant) advance["new_najemca"] = tenant;
        if (R(apartment, "new_wasciciel") is { } owner) advance["new_kontaktczynszid"] = owner;
        if (R(apartment, "new_wlasciciel2") is { } owner2) advance["new_wasciciellokalu"] = owner2;
        var advanceId = await Svc.CreateAsync(advance);
        await Svc.CreateAsync(new Entity("annotation")
        {
            ["notetext"] = note,
            ["objectid"] = new EntityReference("new_czynsz", advanceId),
            ["objecttypecode"] = "new_czynsz",
        });
        return null;
    }
    private async Task<Guid?> ContactLocalIdAsync(Guid contactId)
    {
        var c = await ContactAsync(contactId, "new_lokal", "new_saldo");
        return c == null ? null : R(c, "new_lokal")?.Id;
    }
    public async Task<decimal> RentBalanceAsync(Guid contactId)
    {
        var c = await ContactAsync(contactId, "new_saldo");
        return c == null ? 0m : -(Dec(c, "new_saldo") ?? 0m); // legacy: -new_Saldo
    }
    public async Task<List<JsonObject>> RentsAsync(Guid contactId)
    {
        var localId = await ContactLocalIdAsync(contactId);
        if (localId == null) return new();
        var rows = await QueryAsync("new_czynsz",
            new[] { "new_kwotarachunku","createdon","new_statusrachunku","new_terminplatnoci",
                "new_datauregulowanianaleznosci" }, q =>
            {
                q.Criteria.AddCondition("new_lokal1", ConditionOperator.Equal, localId.Value);
                q.Criteria.AddCondition("createdon", ConditionOperator.GreaterThan,
                    DateTime.UtcNow.AddMonths(-13));
                q.AddOrder("createdon", OrderType.Descending);
            });
        return rows.Select(e => new JsonObject
        {
            ["amount"] = Dec(e, "new_kwotarachunku"),
            ["createDate"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon")),
            ["status"] = O(e, "new_statusrachunku") == null ? null : Fmt(e, "new_statusrachunku"),
            ["paymentDays"] = LegacyMap.RentPaymentDays(O(e, "new_terminplatnoci") ?? 0),
            // Internal only (stripped by GetRents): legacy RentHeader fields.
            ["_paymentDate"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("new_datauregulowanianaleznosci")),
        }).ToList();
    }
    public async Task<List<JsonObject>> PaidRentsAsync(Guid contactId)
    {
        var localId = await ContactLocalIdAsync(contactId);
        if (localId == null) return new();
        var rows = await QueryAsync("new_wplatyzaliczkiczynszowej",
            new[] { "new_kwotawplaty","createdon","new_nazwisko","new_lokal","new_typlplatnosci" },
            q =>
            {
                q.Criteria.AddCondition("new_lokal", ConditionOperator.Equal, localId.Value);
                q.Criteria.AddCondition("new_kontakt", ConditionOperator.Equal, contactId);
                q.Criteria.AddCondition("createdon", ConditionOperator.GreaterThan,
                    DateTime.UtcNow.AddMonths(-13));
                q.AddOrder("createdon", OrderType.Descending);
            });
        return rows.Select(e => new JsonObject
        {
            ["amount"] = Dec(e, "new_kwotawplaty"),
            ["createDate"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon")),
            ["paymentType"] = O(e, "new_typlplatnosci") is int t ? LegacyMap.PaymentType(t) : "",
            ["name"] = R(e, "new_nazwisko")?.Name ?? "",
            ["local"] = R(e, "new_lokal")?.Name ?? "",
        }).ToList();
    }
    public async Task<List<JsonObject>> IncomesAsync(Guid communityId, DateTime sinceUtc)
    {
        var rows = await QueryAsync("new_wplatyzaliczkiczynszowej",
            new[] { "createdon","new_nazwisko","new_lokal","new_kwotawplaty","new_typlplatnosci",
                "new_odbiorca","ownerid" }, q =>
            {
                q.Criteria.AddCondition("new_platnoscdla", ConditionOperator.Equal, communityId);
                q.Criteria.AddCondition("createdon", ConditionOperator.GreaterThan, sinceUtc);
                q.AddOrder("createdon", OrderType.Descending);
            });
        return rows.Select(e => new JsonObject
        {
            ["date"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon") ?? DateTime.UtcNow),
            ["name"] = R(e, "new_nazwisko")?.Name ?? "",
            ["local"] = R(e, "new_lokal")?.Name ?? "",
            ["amount"] = Dec(e, "new_kwotawplaty") ?? 0m,
            ["paymentType"] = O(e, "new_typlplatnosci") is int t ? LegacyMap.PaymentType(t) : "",
            ["recipient"] = R(e, "new_odbiorca")?.Name ?? "",
            ["owner"] = R(e, "ownerid")?.Name ?? "",
        }).ToList();
    }
    public async Task<List<JsonObject>> BillsAsync(Guid communityId, DateTime sinceUtc)
    {
        var rows = await QueryAsync("new_fakturawprowadzanie",
            new[] { "createdon","new_rodzajrachunku","new_identyfikatorfakruty","new_status",
                "new_wystawca","new_cznakwota" }, q =>
            {
                q.Criteria.AddCondition("new_wprowadzonedokumentyid", ConditionOperator.Equal, communityId);
                q.Criteria.AddCondition("createdon", ConditionOperator.GreaterThan, sinceUtc);
                q.AddOrder("createdon", OrderType.Descending);
            });
        return rows.Select(e => new JsonObject
        {
            ["date"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon") ?? DateTime.MinValue),
            ["name"] = O(e, "new_rodzajrachunku") is int t ? LegacyMap.AccountTypeName(t) : "",
            ["invoiceId"] = S(e, "new_identyfikatorfakruty"),
            ["status"] = O(e, "new_status") is int s ? LegacyMap.StatusPay(s) : "",
            ["exhibitor"] = R(e, "new_wystawca")?.Name ?? "",
            ["amount"] = Dec(e, "new_cznakwota"),
        }).ToList();
    }
    public async Task<List<JsonObject>> InvoicesAsync(Guid communityId, DateTime sinceUtc)
    {
        var rows = await QueryAsync("invoice",
            new[] { "createdon","new_rodzajrachunku","invoicenumber","statecode","customerid",
                "totalamount" }, q =>
            {
                q.Criteria.AddCondition("customerid", ConditionOperator.Equal, communityId);
                q.Criteria.AddCondition("createdon", ConditionOperator.GreaterThan, sinceUtc);
                q.AddOrder("createdon", OrderType.Descending);
            });
        return rows.Select(e => new JsonObject
        {
            ["date"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon") ?? DateTime.MinValue),
            ["type"] = O(e, "new_rodzajrachunku") is int t ? LegacyMap.AccountTypeName(t) : "",
            ["invoiceId"] = S(e, "invoicenumber"),
            ["status"] = Fmt(e, "statecode") ?? "",
            ["client"] = R(e, "customerid")?.Name ?? "",
            ["amount"] = Dec(e, "totalamount") ?? 0m,
        }).ToList();
    }
    private async Task<Dictionary<int, string>> OptionLabelsAsync(string entity, string attribute)
    {
        var map = new Dictionary<int, string>();
        try
        {
            var resp = (RetrieveAttributeResponse)await Svc.ExecuteAsync(new RetrieveAttributeRequest
                { EntityLogicalName = entity, LogicalName = attribute, RetrieveAsIfPublished = true });
            if (resp.AttributeMetadata is EnumAttributeMetadata meta)
                foreach (var o in meta.OptionSet.Options)
                    if (o.Value.HasValue)
                        map[o.Value.Value] = o.Label?.LocalizedLabels is { Count: > 0 } l
                            ? l[0].Label : "";
        }
        catch { /* labels only; legacy crashed, we return "" */ }
        return map;
    }
    public async Task<List<JsonObject>> ProfitsAsync(Guid communityId, DateTime sinceUtc)
    {
        var rows = await QueryAsync("new_przychod",
            new[] { "createdon","new_name","new_lacznakwota","new_rodzajrachunku","new_status",
                "new_wystawcarachunku","ownerid" }, q =>
            {
                q.Criteria.AddCondition("new_wystawcarachunku", ConditionOperator.Equal, communityId);
                q.Criteria.AddCondition("createdon", ConditionOperator.GreaterThan, sinceUtc);
                q.AddOrder("createdon", OrderType.Descending);
            });
        var types = await OptionLabelsAsync("new_przychod", "new_rodzajrachunku");
        var statuses = await OptionLabelsAsync("new_przychod", "new_status");
        return rows.Select(e => new JsonObject
        {
            ["date"] = LegacyMap.Date(e.GetAttributeValue<DateTime?>("createdon") ?? DateTime.MinValue),
            ["name"] = S(e, "new_name"), ["amount"] = Dec(e, "new_lacznakwota") ?? 0m,
            ["type"] = O(e, "new_rodzajrachunku") is int t && types.TryGetValue(t, out var tv) ? tv : "",
            ["status"] = O(e, "new_status") is int s && statuses.TryGetValue(s, out var sv) ? sv : "",
            ["exhibitor"] = R(e, "new_wystawcarachunku")?.Name ?? "",
            ["owner"] = R(e, "ownerid")?.Name ?? "",
        }).ToList();
    }
    private static List<JsonObject> ByNameLength(List<JsonObject> rows) => rows
        .OrderBy(x => (x["name"]?.GetValue<string>() ?? "").Length)
        .ThenBy(x => x["name"]?.GetValue<string>() ?? "").ToList();
    public async Task<List<JsonObject>> LocalsAsync(Guid contactId, bool isAdmin)
    {
        var cols = new[] { "new_name","new_typ","new_budynek","new_ulica",
            "new_powierzchniaieszkaniawm2","new_udzialwbudynku","new_wlasciciel","new_stanprawny" };
        List<Entity> rows;
        if (isAdmin)
            // Legacy quirk kept: admin locals filter community == contact id.
            rows = await QueryAsync("new_lokal", cols,
                q => q.Criteria.AddCondition("new_wsplnota", ConditionOperator.Equal, contactId));
        else
            rows = await QueryAsync("new_lokal", cols, q =>
            {
                var or = new FilterExpression(LogicalOperator.Or);
                foreach (var a in new[] { "new_wasciciel","new_wlasciciel","new_wlasciciel2",
                    "new_wasciciel3","new_najemca1" })
                    or.AddCondition(a, ConditionOperator.Equal, contactId);
                q.Criteria.AddFilter(or);
            });
        var result = rows.Select(e => new JsonObject
        {
            ["name"] = S(e, "new_name"),
            ["type"] = O(e, "new_typ")?.ToString(),
            ["building"] = R(e, "new_budynek")?.Name, ["street"] = R(e, "new_ulica")?.Name,
            ["area"] = Dec(e, "new_powierzchniaieszkaniawm2") ?? 0m,
            ["participation"] = e.GetAttributeValue<double?>("new_udzialwbudynku") ?? 0d,
            ["owner"] = R(e, "new_wlasciciel")?.Name,
            ["status"] = O(e, "new_stanprawny") is int s ? LegacyMap.LocalStatus(s) : null,
        }).ToList();
        return isAdmin ? ByNameLength(result) : result;
    }
    public async Task<List<JsonObject>> BasementsAsync(Guid contactId, bool isAdmin, Guid communityId)
    {
        var cols = new[] { "new_name","new_budynek","new_ulica","new_powierzchniawm2",
            "new_udzialwpowierdzchnibudynku","new_wlasciciel1","new_statusprawny",
            "new_kodpocztowy","new_miejscowosc" };
        List<Entity> rows;
        if (isAdmin)
        {
            var buildings = await QueryAsync("new_budynek", new[] { "new_name" },
                q => q.Criteria.AddCondition("new_wsplnota", ConditionOperator.Equal, communityId));
            rows = new();
            foreach (var b in buildings)
                rows.AddRange(await QueryAsync("new_piwnica", cols,
                    q => q.Criteria.AddCondition("new_budynek", ConditionOperator.Equal, b.Id)));
        }
        else
            rows = await QueryAsync("new_piwnica", cols, q =>
            {
                var or = new FilterExpression(LogicalOperator.Or);
                foreach (var a in new[] { "new_wlasciciel1","new_wlasciciel2","new_wlasciciel3",
                    "new_najemca" })
                    or.AddCondition(a, ConditionOperator.Equal, contactId);
                q.Criteria.AddFilter(or);
            });
        var result = rows.Select(e => new JsonObject
        {
            ["name"] = S(e, "new_name"), ["building"] = R(e, "new_budynek")?.Name,
            ["street"] = R(e, "new_ulica")?.Name,
            ["area"] = Dec(e, "new_powierzchniawm2") ?? 0m,
            ["participation"] = e.GetAttributeValue<double?>("new_udzialwpowierdzchnibudynku") ?? 0d,
            ["owner"] = R(e, "new_wlasciciel1")?.Name,
            ["status"] = O(e, "new_statusprawny") is int s ? LegacyMap.LegalStatus(s) : null,
            // Internal only (GarageModel mapping in the legacy controller bug).
            ["_postalCode"] = R(e, "new_kodpocztowy")?.Name,
            ["_city"] = R(e, "new_miejscowosc")?.Name,
        }).ToList();
        return isAdmin ? ByNameLength(result) : result;
    }
    public async Task<List<JsonObject>> ParkingsAsync(Guid contactId, bool isAdmin, Guid communityId)
    {
        var cols = new[] { "new_name","new_adres1","new_kodpocztowy","new_miejcowosc",
            "new_powerzchniawm2","new_wlasciciel","new_statusprawny" };
        List<Entity> rows;
        if (isAdmin)
        {
            var realEstate = await OneAsync("new_nieruchomosc", new[] { "new_name" },
                q => q.Criteria.AddCondition("new_wspolnota", ConditionOperator.Equal, communityId));
            rows = realEstate == null ? new() : await QueryAsync("new_miejsceparkingowe", cols,
                q => q.Criteria.AddCondition("new_parking1id", ConditionOperator.Equal, realEstate.Id));
        }
        else
            rows = await QueryAsync("new_miejsceparkingowe", cols,
                q => q.Criteria.AddCondition("new_wlasciciel", ConditionOperator.Equal, contactId));
        var result = rows.Select(e => new JsonObject
        {
            ["name"] = S(e, "new_name"), ["street"] = R(e, "new_adres1")?.Name,
            ["postalCode"] = R(e, "new_kodpocztowy")?.Name,
            ["city"] = R(e, "new_miejcowosc")?.Name,
            ["area"] = Dec(e, "new_powerzchniawm2") ?? 0m,
            ["owner"] = R(e, "new_wlasciciel")?.Name,
            ["status"] = O(e, "new_statusprawny") is int s ? LegacyMap.LegalStatus(s) : null,
        }).ToList();
        return isAdmin ? ByNameLength(result) : result;
    }
    public async Task<string?> ContactCountryNameAsync(Guid contactId)
    {
        var c = await ContactAsync(contactId, "new_kraj");
        return c == null ? null : R(c, "new_kraj")?.Name;
    }
    public async Task<string?> OrderCountryNameAsync(Guid providerContactId, Guid orderId)
    {
        var account = await OneAsync("account", new[] { "name" },
            q => q.Criteria.AddCondition("primarycontactid", ConditionOperator.Equal, providerContactId));
        if (account == null) return null;
        var order = await OneAsync("new_zlecenieuslugi",
            new[] { "new_firmaprzyjmujacazlecenie", "new_panstwo" }, q =>
            {
                q.Criteria.AddCondition("new_zlecenieuslugid", ConditionOperator.Equal, orderId);
                q.Criteria.AddCondition("new_firmaprzyjmujacazlecenie", ConditionOperator.Equal, account.Id);
            });
        return order == null ? null : R(order, "new_panstwo")?.Name;
    }
    public async Task CreateInvoiceAsync(Guid userContactId, decimal amount, string? currency, Guid orderId)
    {
        // Legacy FinanceApiRepository.CreateInvoice: contact price list ->
        // invoice (customer=contact, total=amount) + detail per product
        // (ProductTypeCode 3) on that price list. currency/orderId unused there.
        EntityReference? priceList = null;
        foreach (var attr in new[] { "pricelist", "new_pricelist" })
        {
            try
            {
                var contact = await ContactAsync(userContactId, attr);
                priceList = contact == null ? null : R(contact, attr);
                if (priceList != null) break;
            }
            catch { /* try next candidate, as GetUserData does */ }
        }
        if (priceList == null) return;
        var level = await OneAsync("pricelevel", new[] { "transactioncurrencyid" },
            q => q.Criteria.AddCondition("pricelevelid", ConditionOperator.Equal, priceList.Id));
        var invoice = new Entity("invoice")
        {
            ["customerid"] = new EntityReference("contact", userContactId),
            ["pricelevelid"] = priceList, ["totalamount"] = new Money(amount),
        };
        if (level != null && R(level, "transactioncurrencyid") is { } cur)
            invoice["transactioncurrencyid"] = cur;
        var invoiceId = await Svc.CreateAsync(invoice);
        var products = await QueryAsync("product",
            new[] { "name", "defaultuomid", "pricelevelid", "producttypecode" }, q =>
            {
                q.Criteria.AddCondition("pricelevelid", ConditionOperator.Equal, priceList.Id);
                q.Criteria.AddCondition("producttypecode", ConditionOperator.Equal, 3);
            });
        foreach (var p in products)
        {
            var detail = new Entity("invoicedetail")
            {
                ["productid"] = new EntityReference("product", p.Id),
                ["quantity"] = 1m,
                ["invoiceid"] = new EntityReference("invoice", invoiceId),
            };
            if (R(p, "defaultuomid") is { } uom) detail["uomid"] = uom;
            await Svc.CreateAsync(detail);
        }
    }
}

// In-memory dev/test repository (no MicrosoftDynamicsCRM configured).
public class InMemoryCommunityFinanceRepository : ICommunityFinanceRepository
{
    public bool Member { get; set; }
    public bool Admin { get; set; }
    public bool ServiceProvider { get; set; }
    public JsonObject? ContactDetails { get; set; }
    public List<BoardMemberRow> Board { get; } = new();
    public List<JsonObject> AnnouncementRows { get; } = new();
    public List<JsonObject> FailureRows { get; } = new();
    public CommunityAccountRow? Community { get; set; }
    public List<JsonObject> MemberRows { get; } = new();
    public List<JsonObject> ManagementRows { get; } = new();
    public decimal Balance { get; set; }
    public List<JsonObject> RentRows { get; } = new();
    public List<JsonObject> PaidRentRows { get; } = new();
    public List<JsonObject> IncomeRows { get; } = new();
    public List<JsonObject> BillRows { get; } = new();
    public List<JsonObject> InvoiceRows { get; } = new();
    public List<JsonObject> ProfitRows { get; } = new();
    public List<JsonObject> LocalRows { get; } = new();
    public List<JsonObject> BasementRows { get; } = new();
    public List<JsonObject> ParkingRows { get; } = new();
    public string? CountryName { get; set; }
    public string? OrderCountry { get; set; }
    public List<(Guid, decimal, string?, Guid)> CreatedInvoices { get; } = new();
    public Task<bool> IsCommunityMemberAsync(Guid c) => Task.FromResult(Member);
    public Task<bool> IsAdminAsync(Guid c) => Task.FromResult(Admin);
    public Task<bool> IsServiceProviderAsync(Guid c) => Task.FromResult(ServiceProvider);
    public Task<JsonObject?> ContactDetailsAsync(Guid c) => Task.FromResult(ContactDetails);
    public Task<List<BoardMemberRow>> BoardMembersAsync(Guid c) => Task.FromResult(Board);
    public Task<List<JsonObject>> AnnouncementsAsync(Guid c) => Task.FromResult(AnnouncementRows);
    public Task<List<JsonObject>> FailureReportsAsync(Guid c) => Task.FromResult(FailureRows);
    public Task<Guid?> RegisterFailureReportAsync(Guid c, RegisterFailureRequest r) =>
        Task.FromResult<Guid?>(Member ? Guid.NewGuid() : null);
    public Task SavePhotoAsync(Guid id, string photo) => Task.CompletedTask;
    public Task<CommunityAccountRow?> CommunityAccountAsync(Guid id) => Task.FromResult(Community);
    public Task<AccountantRow?> AccountantAsync(Guid id) => Task.FromResult<AccountantRow?>(null);
    public Task<List<JsonObject>> CommunityMembersAsync(Guid id) => Task.FromResult(MemberRows);
    public Task<List<JsonObject>> CommunityManagementAsync(CommunityAccountRow c) =>
        Task.FromResult(ManagementRows);
    public Task<string?> AddAdvanceAsync(string a, decimal amount, string note) =>
        Task.FromResult<string?>(Guid.TryParse(a, out _) ? null : "552");
    public Task<decimal> RentBalanceAsync(Guid c) => Task.FromResult(Balance);
    public Task<List<JsonObject>> RentsAsync(Guid c) => Task.FromResult(RentRows);
    public Task<List<JsonObject>> PaidRentsAsync(Guid c) => Task.FromResult(PaidRentRows);
    public Task<List<JsonObject>> IncomesAsync(Guid id, DateTime s) => Task.FromResult(IncomeRows);
    public Task<List<JsonObject>> BillsAsync(Guid id, DateTime s) => Task.FromResult(BillRows);
    public Task<List<JsonObject>> InvoicesAsync(Guid id, DateTime s) => Task.FromResult(InvoiceRows);
    public Task<List<JsonObject>> ProfitsAsync(Guid id, DateTime s) => Task.FromResult(ProfitRows);
    public Task<List<JsonObject>> LocalsAsync(Guid c, bool a) => Task.FromResult(LocalRows);
    public Task<List<JsonObject>> BasementsAsync(Guid c, bool a, Guid id) => Task.FromResult(BasementRows);
    public Task<List<JsonObject>> ParkingsAsync(Guid c, bool a, Guid id) => Task.FromResult(ParkingRows);
    public Task<string?> ContactCountryNameAsync(Guid c) => Task.FromResult(CountryName);
    public Task<string?> OrderCountryNameAsync(Guid p, Guid o) => Task.FromResult(OrderCountry);
    public Task CreateInvoiceAsync(Guid u, decimal amount, string? currency, Guid orderId)
    { CreatedInvoices.Add((u, amount, currency, orderId)); return Task.CompletedTask; }
}

public static class CommunityFinanceEndpoints
{
    internal record Caller(TokenClaims Claims, UserDetailsRow Details, Guid CrmId);
    internal static async Task<JsonElement?> BodyAsync(HttpRequest req)
    {
        try
        {
            var raw = await new StreamReader(req.Body).ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var el = JsonSerializer.Deserialize<JsonElement>(raw);
            return el.ValueKind == JsonValueKind.Object ? el : null;
        }
        catch { return null; }
    }
    internal static IResult Err(string code) => ApiError.Bad(code, "Validation failed.");
    // Api-Key (401/503) + Bearer (401/501) + LoggedUserDetails -> CRM id.
    // Missing details/CRM id was an unhandled legacy 500; here 400 code 515
    // (the legacy Payment code for missing user details), no detail leaked.
    internal static async Task<(Caller?, IResult?)> AuthorizeAsync(HttpRequest req,
        LegacyConfig cfg, TokenService tokens, IUserDetailsRepository details,
        bool providerOnly = false)
    {
        if (!Auth.HasAppKey(req, cfg)) return (null, ApiError.ApiKeyUnauthorized());
        var claims = tokens.Validate(Auth.Bearer(req));
        if (claims == null) return (null, ApiError.TokenUnauthorized());
        if (providerOnly && claims.AccountTypeId
                != MarketplaceUtil.ServiceProviderAccountType.ToString())
            return (null, ApiError.TokenUnauthorized());
        var row = await details.ByUserIdAsync(claims.UserId);
        if (row == null || !Guid.TryParse(row.UserIdCrm, out var crmId))
            return (null, Err("515"));
        return (new Caller(claims, row, crmId), null);
    }
    public static JsonArray Arr(IEnumerable<JsonObject> items) =>
        new(items.Select(x => (JsonNode)x.DeepClone()).ToArray());
    public static JsonObject Envelope(JsonNode? data, string? messages = null) => new()
    { ["status"] = "OK", ["messages"] = messages, ["data"] = data };
    public static JsonObject ErrorEnvelope(string code) => new()
    { ["status"] = "ERROR", ["code"] = code, ["message"] = "", ["data"] = "" };
    internal static async Task<bool> IsAdminAsync(Caller caller, ICommunityFinanceRepository repo) =>
        caller.Claims.AccountTypeId == "100000000" || await repo.IsAdminAsync(caller.CrmId);
    // Old-style community resolution: admin may select a community, others
    // are pinned to their own UserCommunityId (legacy GetCommunity).
    internal static Guid ResolveCommunity(Caller caller, ListParameter p, bool isAdmin) =>
        isAdmin ? p.SelectedCommunityId
        : Guid.TryParse(caller.Details.UserCommunityId, out var own) ? own : Guid.Empty;

    public static void MapCommunityFinance(this WebApplication app)
    {
        var cfg = app.Services.GetRequiredService<LegacyConfig>();
        ICommunityFinanceRepository repo = cfg.HasDynamics
            ? new DataverseCommunityFinanceRepository(
                app.Services.GetRequiredService<DataverseClientFactory>())
            : new InMemoryCommunityFinanceRepository();
        IUserDetailsRepository details = new SqlUserDetailsRepository(
            app.Services.GetRequiredService<SqlConnectionFactory>(),
            app.Services.GetRequiredService<IMobileAccountRepository>());
        MapCommunity(app, repo, details);
        MapFinance(app, repo, details);
        MapRealEstate(app, repo, details);
        // Shared with Payment/Checkout (same CRM/SQL stores).
        CommunityFinanceShared.Repo = repo;
        CommunityFinanceShared.Details = details;
    }

    private static void MapCommunity(WebApplication app, ICommunityFinanceRepository repo,
        IUserDetailsRepository details)
    {
        app.MapGet("/api/Community/CheckIfCommunityMember", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            return Results.Ok(await repo.IsCommunityMemberAsync(caller!.CrmId));
        });
        app.MapGet("/api/Community/GetContactDetails", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            var community = await repo.ContactDetailsAsync(caller!.CrmId);
            return community == null ? Err("298") : Results.Json(community);
        });
        app.MapGet("/api/Community/GetCommunityBoardMembers", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            var rows = await repo.BoardMembersAsync(caller!.CrmId);
            if (rows.Count == 0) return Err("298");
            var position = LegacyMap.BoardPosition(MarketplaceUtil.CultureOf(req));
            return Results.Json(Arr(rows.Select(r => new JsonObject
            {
                ["position"] = position, ["fullName"] = r.FullName,
                ["phone"] = r.Phone, ["email"] = r.Email,
            })));
        });
        app.MapGet("/api/Community/GetAnnouncements", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            if (!await repo.IsCommunityMemberAsync(caller!.CrmId)) return Err("298");
            return Results.Json(Arr(await repo.AnnouncementsAsync(caller.CrmId)));
        });
        app.MapGet("/api/Community/GetFailureReports", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens, IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            if (!await repo.IsCommunityMemberAsync(caller!.CrmId)) return Err("298");
            var rows = await repo.FailureReportsAsync(caller.CrmId);
            foreach (var row in rows)
                if (Guid.TryParse(row["id"]?.GetValue<string>(), out var id))
                    row["photoUrl"] = (await market.PhotosAsync(id)).FirstOrDefault();
            return Results.Json(Arr(rows));
        });
        app.MapPost("/api/Community/RegisterFailureReport", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens, IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var request = RegisterFailureRequest.Parse(body.Value);
            if (request.Validate() is string code) return Err(code);
            if (!await repo.IsCommunityMemberAsync(caller!.CrmId)) return Err("298");
            var subjects = await market.SubjectsAsync(
                Guid.Parse("785d1889-63ef-e111-8c45-984be17c9a93"),
                MarketplaceUtil.CultureOf(req), false);
            if (!subjects.Any(x => x.Id == request.SubjectId)) return Err("302");
            var incidentId = await repo.RegisterFailureReportAsync(caller.CrmId, request);
            if (incidentId == null) return Err("298");
            if (!string.IsNullOrEmpty(request.Photo))
                await repo.SavePhotoAsync(incidentId.Value, request.Photo);
            return Results.NoContent();
        });
        // Old-style envelope actions (class-level ApiAuthorize applies).
        async Task<IResult> Old(HttpRequest req, LegacyConfig cfg, TokenService tokens,
            string errorCode, Func<Caller, ListParameter, Task<JsonNode?>> body,
            string? messages = null)
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            try
            {
                var p = ListParameter.Parse(await BodyAsync(req));
                return Results.Json(Envelope(await body(caller!, p), messages));
            }
            catch { return Results.Json(ErrorEnvelope(errorCode)); }
        }
        app.MapPost("/api/Community/GetCommunity", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "054", async (caller, p) =>
            {
                var id = ResolveCommunity(caller, p, await IsAdminAsync(caller, repo));
                var row = await repo.CommunityAccountAsync(id)
                    ?? throw new InvalidOperationException("community not found");
                return row.Community;
            }));
        app.MapPost("/api/Community/GetCommunityInfo", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "055", async (caller, p) =>
            {
                var id = ResolveCommunity(caller, p, await IsAdminAsync(caller, repo));
                var row = await repo.CommunityAccountAsync(id)
                    ?? throw new InvalidOperationException("community not found");
                return row.Info;
            }));
        app.MapPost("/api/Community/GetCommunityFinanceInfo", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "056", async (caller, p) =>
            {
                var id = ResolveCommunity(caller, p, await IsAdminAsync(caller, repo));
                var row = await repo.CommunityAccountAsync(id)
                    ?? throw new InvalidOperationException("community not found");
                return row.Finance;
            }));
        app.MapPost("/api/Community/GetCommunityMembers", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "057", async (caller, p) =>
            {
                var own = Guid.TryParse(caller.Details.UserCommunityId, out var id)
                    ? id : Guid.Empty;
                return Arr(await repo.CommunityMembersAsync(own));
            }, messages: ""));
        app.MapPost("/api/Community/GetCommunityManagement", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "058", async (caller, p) =>
            {
                var id = ResolveCommunity(caller, p, await IsAdminAsync(caller, repo));
                var row = await repo.CommunityAccountAsync(id)
                    ?? throw new InvalidOperationException("community not found");
                var rows = await repo.CommunityManagementAsync(row);
                foreach (var r in rows)
                    r["title"] = LegacyMap.BoardPosition(MarketplaceUtil.CultureOf(req));
                return Arr(rows);
            }, messages: ""));
        async Task<IResult> AddAdvance(HttpRequest req, LegacyConfig cfg, TokenService tokens)
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            var body = await BodyAsync(req);
            var apartmentId = body == null ? null : JsonIn.S(body.Value, "apartmentId");
            var amount = body == null ? null : JsonIn.D(body.Value, "amount");
            var note = body == null ? null : JsonIn.S(body.Value, "note");
            // Legacy AddAdvanceRequest.IsValid: any missing field -> 502.
            if (string.IsNullOrEmpty(apartmentId) || amount == null
                || string.IsNullOrEmpty(note)) return Err("502");
            var code = await repo.AddAdvanceAsync(apartmentId, (decimal)amount.Value, note);
            return code == null ? Results.StatusCode(200) : Err(code);
        }
        app.MapPost("/api/Community/advances/add", AddAdvance);
        app.MapPost("/api/Community/AddAdvance", AddAdvance); // conventional-route alias
    }

    private static void MapFinance(WebApplication app, ICommunityFinanceRepository repo,
        IUserDetailsRepository details)
    {
        app.MapGet("/api/Finance/GetRentBalance", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IConfiguration config) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            if (!await repo.IsCommunityMemberAsync(caller!.CrmId)) return Err("298");
            var balance = await repo.RentBalanceAsync(caller.CrmId);
            var rents = await repo.RentsAsync(caller.CrmId);
            var currency = config["Currency"]
                ?? Environment.GetEnvironmentVariable("Currency");
            var culture = MarketplaceUtil.CultureOf(req);
            var last = rents.FirstOrDefault(); // list is newest-first
            return Results.Json(new JsonObject
            {
                ["balance"] = LegacyMap.Money(balance, currency, culture),
                ["lastRent"] = last == null ? null : new JsonObject
                {
                    ["amount"] = LegacyMap.Money(
                        last["amount"]?.GetValue<decimal?>(), currency, culture),
                    ["createDate"] = last["createDate"]?.DeepClone(),
                    ["paymentDate"] = last["_paymentDate"]?.DeepClone(),
                },
            });
        });
        app.MapGet("/api/Finance/GetRents", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            if (!await repo.IsCommunityMemberAsync(caller!.CrmId)) return Err("298");
            var rows = await repo.RentsAsync(caller.CrmId);
            foreach (var r in rows) r.Remove("_paymentDate");
            return Results.Json(Arr(rows));
        });
        app.MapGet("/api/Finance/GetPaidRents", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, details);
            if (err != null) return err;
            if (!await repo.IsCommunityMemberAsync(caller!.CrmId)) return Err("298");
            return Results.Json(Arr(await repo.PaidRentsAsync(caller.CrmId)));
        });
        // Old-style: no ApiAuthorize attribute; TokenIsValid only. Invalid
        // token -> legacy returned null (204). Community access is enforced
        // here (selected community must be the caller's own, or admin with
        // switchAdmin) because GetUserPackageNarrow is in the missing base.
        async Task<IResult> Old(HttpRequest req, LegacyConfig cfg, TokenService tokens,
            string errorCode, Func<Guid, DateTime, Task<List<JsonObject>>> body)
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var claims = tokens.Validate(Auth.Bearer(req));
            if (claims == null) return Results.NoContent();
            try
            {
                var row = await details.ByUserIdAsync(claims.UserId);
                if (row == null || !Guid.TryParse(row.UserIdCrm, out var crmId))
                    return Results.Json(ErrorEnvelope(errorCode));
                var p = ListParameter.Parse(await BodyAsync(req));
                var own = Guid.TryParse(row.UserCommunityId, out var ownId) ? ownId : Guid.Empty;
                var caller = new Caller(claims, row, crmId);
                var isAdmin = await IsAdminAsync(caller, repo);
                if (p.SelectedCommunityId != Guid.Empty && p.SelectedCommunityId != own
                    && !(isAdmin && p.SwitchAdmin))
                    return Results.Json(ErrorEnvelope(errorCode));
                // Package narrowing reconstructed: admins see all history,
                // members the last 13 months (as GetRents/GetPaidRents).
                var since = isAdmin && p.SwitchAdmin
                    ? DateTime.MinValue : DateTime.UtcNow.AddMonths(-13);
                return Results.Json(Envelope(Arr(await body(p.SelectedCommunityId, since))));
            }
            catch { return Results.Json(ErrorEnvelope(errorCode)); }
        }
        app.MapPost("/api/Finance/GetIncomes", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "061", repo.IncomesAsync));
        app.MapPost("/api/Finance/GetBills", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "062", repo.BillsAsync));
        app.MapPost("/api/Finance/GetInvoices", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "063", repo.InvoicesAsync));
        app.MapPost("/api/Finance/GetProfits", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "064", repo.ProfitsAsync));
    }

    private static void MapRealEstate(WebApplication app, ICommunityFinanceRepository repo,
        IUserDetailsRepository details)
    {
        async Task<IResult> Old(HttpRequest req, LegacyConfig cfg, TokenService tokens,
            string errorCode, Func<Caller, bool, Guid, Task<List<JsonObject>>> body)
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var claims = tokens.Validate(Auth.Bearer(req));
            if (claims == null) return Results.NoContent(); // legacy return null
            try
            {
                var row = await details.ByUserIdAsync(claims.UserId);
                if (row == null || !Guid.TryParse(row.UserIdCrm, out var crmId))
                    return Results.Json(ErrorEnvelope(errorCode));
                var caller = new Caller(claims, row, crmId);
                var own = Guid.TryParse(row.UserCommunityId, out var ownId) ? ownId : Guid.Empty;
                return Results.Json(Envelope(Arr(await body(caller,
                    await IsAdminAsync(caller, repo), own))));
            }
            catch { return Results.Json(ErrorEnvelope(errorCode)); }
        }
        app.MapPost("/api/RealEstate/GetLocals", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "067",
            (caller, isAdmin, own) => repo.LocalsAsync(caller.CrmId, isAdmin)));
        app.MapPost("/api/RealEstate/GetBasements", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "068",
            async (caller, isAdmin, own) =>
            {
                var rows = await repo.BasementsAsync(caller.CrmId, isAdmin, own);
                foreach (var r in rows) { r.Remove("_postalCode"); r.Remove("_city"); }
                return rows;
            }));
        // Legacy bug kept: GetGarages calls GetBasements and maps those rows
        // onto GarageModel (name/street/postalCode/city/area/owner/status).
        app.MapPost("/api/RealEstate/GetGarages", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "069",
            async (caller, isAdmin, own) =>
            {
                var rows = await repo.BasementsAsync(caller.CrmId, isAdmin, own);
                return rows.Select(r => new JsonObject
                {
                    ["name"] = r["name"]?.DeepClone(), ["street"] = r["street"]?.DeepClone(),
                    ["postalCode"] = r["_postalCode"]?.DeepClone(),
                    ["city"] = r["_city"]?.DeepClone(), ["area"] = r["area"]?.DeepClone(),
                    ["owner"] = r["owner"]?.DeepClone(), ["status"] = r["status"]?.DeepClone(),
                }).ToList();
            }));
        app.MapPost("/api/RealEstate/GetParkings", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens) => Old(req, cfg, tokens, "070",
            (caller, isAdmin, own) => repo.ParkingsAsync(caller.CrmId, isAdmin, own)));
    }
}
// Set by MapCommunityFinance so MapPaymentCheckout reuses the same stores
// without extra Program.cs DI registrations.
public static class CommunityFinanceShared
{
    public static ICommunityFinanceRepository? Repo { get; set; }
    public static IUserDetailsRepository? Details { get; set; }
}
