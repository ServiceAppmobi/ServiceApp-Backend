using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
namespace ServiceApp.MobileApi;
// Stage 4A marketplace core: legacy Service/Provider/Client/Dictionaries/
// Notifications controllers (api/{controller}/{action}), identical routes,
// JSON field names (incl. legacy typos), validation/error codes and config
// key names. Data: Dynamics CRM/Dataverse (MicrosoftDynamicsCRM) for orders,
// companies, subjects, devices; SQL (DefaultConnection, via the existing
// IMobileAccountRepository) only to resolve token user -> CRM contact id,
// exactly as legacy LoggedUserDetails did. No secret values in code.
// Stage 5A adds push sending (Push.cs, legacy PushNotificationAdapter
// contract/config keys) and the Google Places nearby-search + InsertContact
// side effect in GetServiceProviders. Still not ported: Client TestPushing,
// Community/Finance/Payment/Checkout/RealEstate controllers, localized
// error-message resources (codes exact, messages English).

public record MarketplaceOp(bool Ok, string? Code = null, Guid? UserId = null);
public record OrderRow(Guid Id, string? ServiceName, string? ServiceId, string? CountryId,
    DateTime? Start, DateTime? End, DateTime? Closed, string? Street, string? Number,
    string? PostalCode, string? City, string? Country, string? IssueDescription,
    int Rating, string? Opinion, double? Lat, double? Lng, string? Distance,
    string? Phone, string? Name, string? Lastname, string? Email, string? ServiceProvider,
    bool? PaymentStarted, bool? IsPaymentRequired, Guid? CustomerId, int StatusCode);
public record CountryRow(Guid Id, string? Name, string? CountryCode, string? AreaCode, bool AiReceptionist);
public record CompanyRow(Guid Id, string? Name, string? Street, string? City, string? PostalCode,
    string? StreetNr, string? Country, int BusinessArea, string? BusinessAreaValue,
    int RatingsNumber, int Rating, string? Description, double Lat, double Lng, double Distance);
// Legacy ContactModel built from Google Places details (GetServiceData) and
// inserted by RegisterApiRepository.InsertContact.
public record PlaceContact(string Name, string Phone, string? Street, string? PostalCode,
    string? City, string Lat, string Lng);

public interface IMarketplaceRepository
{
    Task<List<CountryRow>> CountriesAsync();
    Task<bool> CountryExistsAsync(Guid id);
    Task<Guid?> CountryIdByCodeAsync(string? code);
    Task<List<(Guid Id, string? Name)>> SubjectsAsync(Guid? parentId, string culture, bool onlyTranslated);
    Task<List<(Guid Id, string? Name)>> AllServiceTypesAsync(string culture);
    Task<List<(int? Id, string? Value)>> OptionSetAsync(string entity, string attribute);
    Task<JsonObject?> ServiceProviderAsync(Guid userId, string culture);
    Task<List<JsonObject>> OpinionsAsync(Guid userId);
    Task<List<CompanyRow>> CompaniesAsync(Guid userId, Guid serviceId, double? lat, double? lng,
        string placeType, List<(int? Id, string? Value)> distances);
    Task<JsonObject?> ServiceRequestAsync(Guid id, string culture);
    Task<Guid> RegisterServiceAsync(RegisterServiceRequest r, Guid userCrmId);
    Task<List<JsonObject>> PromotionRecipientsAsync(Guid providerId, double radiusKm, int? max);
    Task<List<OrderRow>> ClientOrdersAsync(Guid userId, string kind, string culture);
    Task<List<OrderRow>> ProviderOrdersAsync(Guid userId, string kind, string culture);
    Task<OrderRow?> ProviderOrderDetailsAsync(Guid userId, Guid id, string kind, string culture);
    Task<MarketplaceOp> AcceptOrderAsync(Guid userId, Guid id);
    Task<MarketplaceOp> RejectOrderAsync(Guid userId, Guid id);
    Task MarkOrderAsPaidAsync(Guid id);
    Task<JsonObject?> OrderAcceptCostAsync(Guid userId);
    Task<MarketplaceOp> CloseOrderAsync(Guid userId, Guid id);
    Task<MarketplaceOp> DeletePendingOrderAsync(Guid userId, Guid id);
    Task<MarketplaceOp> SetDatesAsync(Guid userId, Guid id, DateTime start, DateTime? end, string? issue);
    Task<MarketplaceOp> SetOpinionAsync(Guid userId, Guid id, int rating, string? opinion);
    Task<MarketplaceOp> RegisterDeviceAsync(Guid contactId, DeviceRequest d);
    Task<MarketplaceOp> DeleteDeviceAsync(Guid contactId, string deviceId);
    Task<List<JsonObject>> DevicesForUserAsync(Guid? contactId);
    Task<List<JsonObject>> DevicesForOrderAsync(Guid orderId);
    Task<List<string>> PhotosAsync(Guid orderId);
    Task<string?> UserCountryIdAsync(Guid contactId);
    // Legacy InsertContact: returns how many contacts were newly inserted.
    Task<int> InsertContactsAsync(List<PlaceContact> contacts, Guid serviceId);
}

// Legacy request models (exact JSON names apps send; parsing is case-insensitive
// like Newtonsoft, output names below are exact).
public record RegisterServiceRequest(string? ServiceId, string? CountryId, string? IssueDescription,
    string? City, string? Street, string? PostalCode, string? StartDateTime, string? EndDateTime,
    string? Number, string? Address, double? Lat, double? Lng, string? PlaceType,
    List<string>? Photos, List<string>? ServiceProviders, string? PromotionValidUntil)
{
    public static RegisterServiceRequest Parse(JsonElement b) => new(
        JsonIn.S(b, "serviceId"), JsonIn.S(b, "countryId"), JsonIn.S(b, "issueDescription"),
        JsonIn.S(b, "city"), JsonIn.S(b, "street"), JsonIn.S(b, "postalCode"),
        JsonIn.S(b, "startDateTime"), JsonIn.S(b, "endDateTime"), JsonIn.S(b, "number"),
        JsonIn.S(b, "address"), JsonIn.D(b, "lat"), JsonIn.D(b, "lng"), JsonIn.S(b, "placeType"),
        JsonIn.StrList(b, "photos"), JsonIn.StrList(b, "serviceProviders"),
        JsonIn.S(b, "promotionValidUntil"));
    // Same order/codes as legacy RegisterServiceModel.IsValid (active checks).
    public string? Validate()
    {
        if (string.IsNullOrEmpty(PlaceType)) return "176";
        if (!int.TryParse(PlaceType, out var placeType)) return "177";
        if (!string.IsNullOrEmpty(IssueDescription) && IssueDescription.Length > 5000) return "237";
        if (!DateTime.TryParse(EndDateTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return "202";
        if (!DateTime.TryParse(StartDateTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return "196";
        if (Photos is { Count: > 0 })
        {
            if (Photos.Count > 3) return "197";
            foreach (var photo in Photos)
            {
                if (string.IsNullOrEmpty(photo)) continue;
                try { if (!MarketplaceUtil.IsJpeg(Convert.FromBase64String(photo))) return "200"; }
                catch { return "200"; }
            }
        }
        if (ServiceProviders is not { Count: > 0 }) return "203";
        foreach (var c in ServiceProviders) if (!Guid.TryParse(c, out _)) return "204";
        switch (placeType)
        {
            case 100000000:
                if (string.IsNullOrEmpty(CountryId)) return "179";
                if (!Guid.TryParse(CountryId, out _)) return "180";
                if (string.IsNullOrEmpty(Street)) return "181";
                if (Street.Trim().Length < 2 || Street.Trim().Length > 300) return "182";
                if (((PostalCode ?? "").Trim().Length is > 0 and < 5) || (PostalCode ?? "").Trim().Length > 50) return "184";
                if ((City ?? "").Trim().Length > 200) return "186";
                if ((Number ?? "").Trim().Length > 0 && !Regex.IsMatch(Number!.Trim(), MarketplaceUtil.BuildingNumberPattern)) return "188";
                if ((Number ?? "").Trim().Length > 6) return "189";
                break;
            case 100000001: break;
            case 100000002:
                if (Lng == null) return "190";
                if (Lat == null) return "192";
                if (!MarketplaceUtil.ValidLatLng(Lat.Value, Lng.Value)) return "194";
                break;
            default: return "178";
        }
        return null;
    }
}
public record GetCompaniesRequest(string? ServiceId, string? CountryId, double? Lat, double? Lng,
    string? PlaceType, string? City, string? Street, string? PostalCode, string? Number)
{
    public static GetCompaniesRequest Parse(JsonElement b) => new(
        JsonIn.S(b, "serviceId"), JsonIn.S(b, "countryId"), JsonIn.D(b, "lat"), JsonIn.D(b, "lng"),
        JsonIn.S(b, "placeType"), JsonIn.S(b, "city"), JsonIn.S(b, "street"),
        JsonIn.S(b, "postalCode"), JsonIn.S(b, "number"));
    // Legacy GetCompaniesModel.IsValid.
    public string? Validate()
    {
        if (string.IsNullOrEmpty(ServiceId)) return "168";
        if (!Guid.TryParse(ServiceId, out _)) return "169";
        if (string.IsNullOrEmpty(PlaceType)) return "216";
        if (!int.TryParse(PlaceType, out var placeType)) return "217";
        switch (placeType)
        {
            case 100000000:
                if ((CountryId ?? "").Length > 0 && !Guid.TryParse(CountryId, out _)) return "219";
                if (((Street ?? "").Trim().Length is > 0 and < 2) || (Street ?? "").Trim().Length > 300) return "221";
                if (((PostalCode ?? "").Trim().Length is > 0 and < 5) || (PostalCode ?? "").Trim().Length > 50) return "223";
                if ((City ?? "").Trim().Length > 200) return "225";
                if ((Number ?? "").Trim().Length > 0 && !Regex.IsMatch(Number!.Trim(), MarketplaceUtil.BuildingNumberPattern)) return "227";
                if ((Number ?? "").Trim().Length > 6) return "228";
                break;
            case 100000001: break;
            case 100000002:
                if (Lng == null) return "229";
                if (Lat == null) return "231";
                if (!MarketplaceUtil.ValidLatLng(Lat.Value, Lng.Value)) return "233";
                break;
            default: return "234";
        }
        return null;
    }
}
public record DeviceRequest(string? DeviceId, string? Handle, int? Platform, bool IsActive)
{
    public static DeviceRequest Parse(JsonElement b) => new(JsonIn.S(b, "deviceId"),
        JsonIn.S(b, "handle"), JsonIn.I(b, "platform"), JsonIn.B(b, "isActive") ?? false);
    public string? ValidateBase() => string.IsNullOrWhiteSpace(DeviceId) ? "276" : null;
    // Legacy DeviceRegistration.IsValid; DevicePlatform iOS=100000000,
    // Android=100000001, Windows=1000000002 (legacy value, kept as-is).
    public string? Validate() => ValidateBase()
        ?? (string.IsNullOrWhiteSpace(Handle) ? "277"
        : Platform is not (100000000 or 100000001 or 1000000002) ? "278" : null);
}
public static class JsonIn
{
    public static JsonElement? Prop(JsonElement b, string name)
    {
        if (b.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in b.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }
    public static string? S(JsonElement b, string n) => Prop(b, n) is { } v
        ? v.ValueKind == JsonValueKind.String ? v.GetString()
        : v.ValueKind == JsonValueKind.Number ? v.ToString() : null : null;
    public static double? D(JsonElement b, string n) => Prop(b, n) is { } v
        ? v.ValueKind == JsonValueKind.Number ? v.GetDouble()
        : v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null : null;
    public static int? I(JsonElement b, string n) => Prop(b, n) is { } v
        ? v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i
        : v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out var j) ? j : null : null;
    public static bool? B(JsonElement b, string n) => Prop(b, n) is { } v
        ? v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null : null;
    public static List<string>? StrList(JsonElement b, string n) => Prop(b, n) is { ValueKind: JsonValueKind.Array } v
        ? v.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : x.ToString()).ToList()
        : null;
    public static Guid? GuidProp(JsonElement b, string n) =>
        Guid.TryParse(S(b, n), out var g) ? g : null;
}
public static class MarketplaceUtil
{
    public const string BuildingNumberPattern = @"^[a-zA-Z0-9]+([.|\/]{1}[a-zA-Z0-9]+)?$";
    public const int ServiceProviderAccountType = 100000006; // legacy AccountType.ServiceProvider
    public static bool ValidLatLng(double lat, double lng) =>
        lat is >= -90 and <= 90 && lng is >= -180 and <= 180;
    public static bool IsJpeg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8
        && b[^2] == 0xFF && b[^1] == 0xD9;
    public static double HaversineKm(double lat1, double lng1, double lat2, double lng2)
    {
        double R(double d) => d * Math.PI / 180;
        var a = Math.Sin(R(lat2 - lat1) / 2) * Math.Sin(R(lat2 - lat1) / 2)
            + Math.Cos(R(lat1)) * Math.Cos(R(lat2)) * Math.Sin(R(lng2 - lng1) / 2) * Math.Sin(R(lng2 - lng1) / 2);
        return 6371 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
    public static string DistanceText(double? lat, double? lng, double? pLat, double? pLng) =>
        lat == null || lng == null || pLat == null || pLng == null ? ""
        : (HaversineKm(lat.Value, lng.Value, pLat.Value, pLng.Value)
            .ToString("0.#", CultureInfo.InvariantCulture) + " km");
    // Legacy RatingTranslator: CRM option <-> 0..5, unknown -> -1.
    public static int FromCrmRating(int? v) => v switch
    { 100000005 => 0, 100000000 => 1, 100000001 => 2, 100000002 => 3, 100000003 => 4, 100000004 => 5, _ => -1 };
    public static int? ToCrmRating(int rating) => rating switch
    { 0 => 100000005, 1 => 100000000, 2 => 100000001, 3 => 100000002, 4 => 100000003, 5 => 100000004, _ => null };
    // Legacy BaseRepository.GetLanguageOption (culture header -> CRM option).
    public static int LanguageOption(string? culture)
    {
        var c = (culture ?? "").ToLowerInvariant().Replace('_', '-');
        var v = c switch
        {
            "pl-pl" => 100000000, "en-us" or "en-gb" => 100000001, "es-es" => 100000003,
            "es-ve" => 100000014, "es-la" => 100000002, "fr-fr" or "fr-be" => 100000004,
            "pt-br" => 100000005, "pt-pt" => 100000006, "es-do" => 100000019,
            "es-ar" => 100000008, "es-uy" => 100000009, "es-py" => 100000010,
            "es-pe" => 100000011, "es-bo" => 100000012, "es-ec" => 100000013,
            "es-cl" => 100000015, "es-co" => 100000016, "es-mx" => 100000017,
            "es-gt" => 100000018, "jp-jp" or "ja-jp" => 100000027, "cn-cn" => 100000030,
            "ru-ru" => 100000028, "tr-tr" => 100000029, "es-us" => 100000026,
            _ => 100000001,
        };
        if (c.Contains("es")) v = 100000014; // legacy: all Spanish override
        if (c.Contains("zh")) v = 100000030;
        return v;
    }
    public static string CultureOf(HttpRequest req)
    {
        var c = req.Headers["culture"].FirstOrDefault()
            ?? req.Headers.AcceptLanguage.FirstOrDefault()?.Split(',')[0];
        return string.IsNullOrWhiteSpace(c) ? "en-US" : c.Trim();
    }
    // Legacy list dates were DateTime.ToString() (server culture); pinned to
    // en-US shape here - verify against live legacy before cutover.
    public static string? LegacyDate(DateTime? d) =>
        d?.ToString("M/d/yyyy h:mm:ss tt", CultureInfo.InvariantCulture);
}

// Dataverse implementation: same entities/fields/status codes as legacy
// repositories (new_zlecenieuslugi order: 1 active, 100000000 closed,
// 100000001 deleted, 100000002 rejected; new_z order-info: 1 active,
// 100000000 inactive). Connection string name unchanged.
public class DataverseMarketplaceRepository : IMarketplaceRepository
{
    private readonly DataverseClientFactory _f;
    public DataverseMarketplaceRepository(DataverseClientFactory f) => _f = f;
    private Microsoft.PowerPlatform.Dataverse.Client.ServiceClient Svc => _f.Client;
    private static string? S(Entity e, string a) => e.GetAttributeValue<string>(a);
    private static EntityReference? R(Entity e, string a) => e.GetAttributeValue<EntityReference>(a);
    private static int? O(Entity e, string a) => e.GetAttributeValue<OptionSetValue>(a)?.Value;
    private static bool? Bl(Entity e, string a) => e.GetAttributeValue<bool?>(a);
    private static double? Dbl(string? s) => double.TryParse((s ?? "").Replace(',', '.'),
        NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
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
    private async Task<Dictionary<Guid, string>> TranslationsAsync(string culture)
    {
        var rows = await QueryAsync("new_tematy_tlumaczenia",
            new[] { "new_temat", "new_tlumaczenie" },
            q => q.Criteria.AddCondition("new_jezyk", ConditionOperator.Equal,
                MarketplaceUtil.LanguageOption(culture)));
        var map = new Dictionary<Guid, string>();
        foreach (var r in rows)
            if (R(r, "new_temat") is { } t && S(r, "new_tlumaczenie") is { } v) map[t.Id] = v;
        return map;
    }
    public async Task<List<CountryRow>> CountriesAsync()
    {
        var rows = await QueryAsync("new_panstwo",
            new[] { "new_name", "new_kodpanstwa", "new_prefix", "new_aireceptionist" },
            q => q.Criteria.AddCondition("new_udostepnij", ConditionOperator.Equal, true));
        return rows.Select(e => new CountryRow(e.Id, S(e, "new_name"), S(e, "new_kodpanstwa"),
                R(e, "new_prefix")?.Name ?? "", Bl(e, "new_aireceptionist") ?? false))
            .OrderBy(x => x.Name).ToList();
    }
    public async Task<bool> CountryExistsAsync(Guid id) =>
        (await CountriesAsync()).Any(x => x.Id == id); // legacy checked GetCountries list
    public async Task<Guid?> CountryIdByCodeAsync(string? code)
    {
        if (string.IsNullOrEmpty(code)) return null;
        var e = await OneAsync("new_panstwo", new[] { "new_name" },
            q => q.Criteria.AddCondition("new_kodpanstwa", ConditionOperator.Equal, code));
        return e?.Id;
    }
    public async Task<List<(Guid, string?)>> SubjectsAsync(Guid? parentId, string culture, bool onlyTranslated)
    {
        var rows = await QueryAsync("subject", new[] { "title", "parentsubjectid" }, q =>
        {
            if (parentId.HasValue)
                q.Criteria.AddCondition("parentsubjectid", ConditionOperator.Equal, parentId.Value);
        });
        var tr = await TranslationsAsync(culture);
        var result = new List<(Guid, string?)>();
        foreach (var e in rows)
        {
            var name = tr.TryGetValue(e.Id, out var t) ? t : null;
            if (onlyTranslated && name == null) continue; // legacy groups/services
            result.Add((e.Id, name ?? S(e, "title")));
        }
        return result;
    }
    public async Task<List<(Guid, string?)>> AllServiceTypesAsync(string culture)
    {
        // Legacy: children of every group under root subject E43D2DF3-...
        var groups = await SubjectsAsync(
            Guid.Parse("E43D2DF3-DA6D-E511-80EA-3863BB35AF60"), culture, false);
        var all = new List<(Guid, string?)>();
        foreach (var g in groups) all.AddRange(await SubjectsAsync(g.Item1, culture, false));
        return all;
    }
    public async Task<List<(int?, string?)>> OptionSetAsync(string entity, string attribute)
    {
        var resp = (RetrieveAttributeResponse)await Svc.ExecuteAsync(new RetrieveAttributeRequest
            { EntityLogicalName = entity, LogicalName = attribute, RetrieveAsIfPublished = true });
        if (resp.AttributeMetadata is not EnumAttributeMetadata meta) return new();
        return meta.OptionSet.Options
            .Select(o => (o.Value, (string?)o.Label?.UserLocalizedLabel?.Label)).ToList();
    }
    private async Task<Guid> GetOrCreateNamedAsync(string entity, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Guid.Empty;
        var e = await OneAsync(entity, new[] { "new_name" },
            q => q.Criteria.AddCondition("new_name", ConditionOperator.Equal, name));
        return e?.Id ?? await Svc.CreateAsync(new Entity(entity) { ["new_name"] = name });
    }
    private async Task<Entity?> ContactAsync(Guid id) => await OneAsync("contact",
        new[] { "firstname", "lastname", "mobilephone", "emailaddress1", "new_ulica", "new_budynek",
            "new_miejscowosc", "new_kodpocztowy", "new_kraj", "new_stanowisko", "new_latgeo",
            "new_lnggeo", "new_oplatazaprzyjeciezlecenia" },
        q => q.Criteria.AddCondition("contactid", ConditionOperator.Equal, id));
    private async Task<Entity?> AccountByContactAsync(Guid contactId) => await OneAsync("account",
        new[] { "name", "primarycontactid", "emailaddress1", "new_nip", "new_obszardzialalnosci", "new_cennik" },
        q => q.Criteria.AddCondition("primarycontactid", ConditionOperator.Equal, contactId));
    public async Task<string?> UserCountryIdAsync(Guid contactId) =>
        R(await ContactAsync(contactId) ?? new Entity("contact"), "new_kraj")?.Id.ToString();
    public async Task<JsonObject?> ServiceProviderAsync(Guid userId, string culture)
    {
        var contact = await ContactAsync(userId);
        if (contact == null) return null;
        var data = new JsonObject
        {
            ["name"] = S(contact, "firstname"), ["surname"] = S(contact, "lastname"),
            ["street"] = R(contact, "new_ulica")?.Name, ["nr"] = S(contact, "new_budynek") ?? "",
            ["city"] = R(contact, "new_miejscowosc")?.Name ?? "",
            ["postalCode"] = R(contact, "new_kodpocztowy")?.Name ?? "",
            ["phone"] = S(contact, "mobilephone"),
            ["country"] = R(contact, "new_kraj")?.Name,
            ["email"] = null, ["companyName"] = null, ["companyNip"] = null,
            ["companyBusinessArea"] = null, ["providedServices"] = null,
        };
        var types = await OptionSetAsync("contact", "new_stanowisko");
        data["accountType"] = types.FirstOrDefault(x => x.Item1 == O(contact, "new_stanowisko")).Item2 ?? "";
        var account = await AccountByContactAsync(userId);
        if (account != null)
        {
            data["companyName"] = S(account, "name");
            data["companyNip"] = S(account, "new_nip");
            data["email"] = S(account, "emailaddress1");
            if (O(account, "new_obszardzialalnosci") is int area)
            {
                var areas = await OptionSetAsync("account", "new_obszardzialalnosci");
                data["companyBusinessArea"] = areas.FirstOrDefault(x => x.Item1 == area).Item2;
            }
            var provided = await QueryAsync("new_swiadczona_usuga",
                new[] { "new_klient", "new_swiadczona_usluga" },
                q => q.Criteria.AddCondition("new_klient", ConditionOperator.Equal, account.Id));
            var tr = await TranslationsAsync(culture);
            var arr = new JsonArray();
            foreach (var p in provided)
                if (R(p, "new_swiadczona_usluga") is { } svc)
                    arr.Add(new JsonObject { ["serviceId"] = svc.Id.ToString(),
                        ["name"] = tr.TryGetValue(svc.Id, out var t) ? t : svc.Name });
            data["providedServices"] = arr;
        }
        data["opinionsCount"] = (await OpinionsAsync(userId)).Count.ToString();
        return data;
    }
    public async Task<List<JsonObject>> OpinionsAsync(Guid userId)
    {
        // Legacy quirk kept: orders where this user was the customer.
        var orders = await QueryAsync("new_zlecenieuslugi",
            new[] { "new_firmaprzyjmujacazlecenie", "new_zadowoleniezuslugi" }, q =>
            {
                q.Criteria.AddCondition("new_uslugazleconaprzez", ConditionOperator.Equal, userId);
                q.Criteria.AddCondition("new_firmaprzyjmujacazlecenie", ConditionOperator.NotNull);
                q.Criteria.AddCondition("new_potwierdzenieprzyjeciazlecenia", ConditionOperator.Equal, true);
                q.Criteria.AddCondition("new_zadowoleniezuslugi", ConditionOperator.NotNull);
            });
        var result = new List<JsonObject>();
        foreach (var o in orders)
        {
            var note = await OneAsync("annotation", new[] { "notetext" }, q =>
            {
                q.Criteria.AddCondition("objectid", ConditionOperator.Equal, o.Id);
                q.Criteria.AddCondition("objecttypecode", ConditionOperator.Equal, "new_zlecenieuslugi");
            });
            result.Add(new JsonObject
            {
                ["name"] = R(o, "new_firmaprzyjmujacazlecenie")?.Name,
                ["rating"] = O(o, "new_zadowoleniezuslugi") ?? 0,
                ["opinion"] = note == null ? null : S(note, "notetext"),
            });
        }
        return result;
    }
    public async Task<List<CompanyRow>> CompaniesAsync(Guid userId, Guid serviceId, double? lat,
        double? lng, string placeType, List<(int?, string?)> distances)
    {
        if (placeType == "100000001")
        {
            var me = await ContactAsync(userId);
            lng = Dbl(me == null ? null : S(me, "new_lnggeo"));
            lat = Dbl(me == null ? null : S(me, "new_latgeo"));
        }
        if (lat == null || lng == null) return new();
        var provided = await QueryAsync("new_swiadczona_usuga", new[] { "new_klient" },
            q => q.Criteria.AddCondition("new_swiadczona_usluga", ConditionOperator.Equal, serviceId));
        var accountIds = provided.Select(p => R(p, "new_klient")?.Id)
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
        var result = new List<CompanyRow>();
        foreach (var accountId in accountIds)
        {
            var a = await OneAsync("account",
                new[] { "name", "new_ulica", "new_kodpocztowy", "new_miejscowo", "new_pastwo",
                    "new_obszardzialalnosci", "new_numerbudynku", "primarycontactid", "description",
                    "businesstypecode" },
                q => q.Criteria.AddCondition("accountid", ConditionOperator.Equal, accountId));
            if (a == null || O(a, "businesstypecode") != 100000001) continue;
            var contactId = R(a, "primarycontactid")?.Id ?? Guid.Empty;
            var c = contactId == Guid.Empty ? null : await ContactAsync(contactId);
            var cLat = Dbl(c == null ? null : S(c, "new_latgeo"));
            var cLng = Dbl(c == null ? null : S(c, "new_lnggeo"));
            if (cLat == null || cLng == null) continue;
            var areaValue = distances.FirstOrDefault(x => x.Item1 == O(a, "new_obszardzialalnosci")).Item2;
            if (!double.TryParse((areaValue ?? "").Replace("km", "").Replace('.', ',').Trim()
                    .Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var areaKm))
                continue;
            var distKm = MarketplaceUtil.HaversineKm(lat.Value, lng.Value, cLat.Value, cLng.Value);
            if (distKm > areaKm) continue;
            var ratings = await QueryAsync("new_zlecenieuslugi", new[] { "new_zadowoleniezuslugi" },
                q => q.Criteria.AddCondition("new_firmaprzyjmujacazlecenie",
                    ConditionOperator.Equal, accountId));
            var values = ratings.Select(r => O(r, "new_zadowoleniezuslugi") ?? 0).ToList();
            result.Add(new CompanyRow(contactId, S(a, "name"), R(a, "new_ulica")?.Name ?? "",
                R(a, "new_miejscowo")?.Name ?? "", R(a, "new_kodpocztowy")?.Name ?? "",
                R(a, "new_numerbudynku")?.Name ?? "", R(a, "new_pastwo")?.Name ?? "",
                O(a, "new_obszardzialalnosci") ?? 0, areaValue, values.Count,
                values.Count == 0 ? 0 : (int)Math.Round(values.Average()),
                S(a, "description"), cLat.Value, cLng.Value, Math.Round(distKm * 1000, 0)));
        }
        return result;
    }
    private static readonly string[] OrderCols =
    {
        "new_name", "new_rodzajuslugi", "new_panstwo", "new_uslugazleconaprzez",
        "new_firmaprzyjmujacazlecenie", "new_ulica", "new_miejscowosc", "new_kodpocztowy",
        "new_numer", "statuscode", "new_potwierdzenieprzyjeciazlecenia", "new_rozpoczeta_platnosc",
        "new_datarozpoczeciazlecenia", "new_datazakonczeniazlecenia", "new_datazamknieciazlecenia",
        "new_latgeo", "new_lnggeo", "new_zadowoleniezuslugi",
    };
    private async Task<OrderRow> MapOrderAsync(Entity o, string culture,
        Dictionary<Guid, string>? tr = null, (double? Lat, double? Lng)? providerGeo = null,
        bool? paymentRequired = null)
    {
        tr ??= await TranslationsAsync(culture);
        var svc = R(o, "new_rodzajuslugi");
        var customer = R(o, "new_uslugazleconaprzez");
        var client = customer == null ? null : await ContactAsync(customer.Id);
        var issue = await OneAsync("annotation", new[] { "notetext" }, q =>
        {
            q.Criteria.AddCondition("objectid", ConditionOperator.Equal, o.Id);
            q.Criteria.AddCondition("objecttypecode", ConditionOperator.Equal, "new_zlecenieuslugi");
            q.Criteria.AddCondition("subject", ConditionOperator.Equal, "Opis problemu");
        });
        var opinionEntity = await OneAsync("new_opiniaklienta",
            new[] { "new_poziomzadowolenia" },
            q => q.Criteria.AddCondition("new_zlecenieuslugi", ConditionOperator.Equal, o.Id));
        string? opinion = null; var rating = MarketplaceUtil.FromCrmRating(
            opinionEntity == null ? null : O(opinionEntity, "new_poziomzadowolenia"));
        if (opinionEntity != null)
        {
            var note = await OneAsync("annotation", new[] { "notetext" }, q =>
            {
                q.Criteria.AddCondition("objectid", ConditionOperator.Equal, opinionEntity.Id);
                q.Criteria.AddCondition("objecttypecode", ConditionOperator.Equal, "new_opiniaklienta");
            });
            opinion = note == null ? null : S(note, "notetext");
        }
        var oLat = Dbl(S(o, "new_latgeo")); var oLng = Dbl(S(o, "new_lnggeo"));
        return new OrderRow(o.Id,
            svc != null && tr.TryGetValue(svc.Id, out var t) ? t : svc?.Name ?? S(o, "new_name"),
            svc?.Id.ToString() ?? "", R(o, "new_panstwo")?.Id.ToString() ?? "",
            o.GetAttributeValue<DateTime?>("new_datarozpoczeciazlecenia"),
            o.GetAttributeValue<DateTime?>("new_datazakonczeniazlecenia"),
            o.GetAttributeValue<DateTime?>("new_datazamknieciazlecenia"),
            R(o, "new_ulica")?.Name ?? "", S(o, "new_numer") ?? "",
            R(o, "new_kodpocztowy")?.Name ?? "", R(o, "new_miejscowosc")?.Name ?? "",
            R(o, "new_panstwo")?.Name ?? "", issue == null ? null : S(issue, "notetext"),
            rating, opinion, oLat, oLng,
            providerGeo == null ? "" : MarketplaceUtil.DistanceText(
                oLat, oLng, providerGeo.Value.Lat, providerGeo.Value.Lng),
            client == null ? null : S(client, "mobilephone"),
            client == null ? null : S(client, "firstname"),
            client == null ? null : S(client, "lastname"),
            client == null ? null : S(client, "emailaddress1"),
            R(o, "new_firmaprzyjmujacazlecenie")?.Name ?? "",
            Bl(o, "new_rozpoczeta_platnosc"), paymentRequired, customer?.Id,
            O(o, "statuscode") ?? 0);
    }
    private async Task<bool> PaymentRequiredAsync(Guid providerContactId, EntityReference? country)
    {
        var contact = await ContactAsync(providerContactId);
        if (contact == null || Bl(contact, "new_oplatazaprzyjeciezlecenia") != true || country == null)
            return false;
        var c = await OneAsync("new_panstwo", new[] { "new_servicefee" },
            q => q.Criteria.AddCondition("new_panstwoid", ConditionOperator.Equal, country.Id));
        return c != null && Bl(c, "new_servicefee") == true;
    }
    public async Task<JsonObject?> ServiceRequestAsync(Guid id, string culture)
    {
        var o = await OneAsync("new_zlecenieuslugi", OrderCols,
            q => q.Criteria.AddCondition("new_zlecenieuslugid", ConditionOperator.Equal, id));
        if (o == null) return null;
        var tr = await TranslationsAsync(culture);
        var svc = R(o, "new_rodzajuslugi");
        Guid parentId = Guid.Empty; string? parentName = null;
        if (svc != null)
        {
            var subject = await OneAsync("subject", new[] { "title", "parentsubjectid" },
                q => q.Criteria.AddCondition("subjectid", ConditionOperator.Equal, svc.Id));
            var parent = subject == null ? null : R(subject, "parentsubjectid");
            if (parent != null)
            {
                parentId = parent.Id;
                parentName = tr.TryGetValue(parent.Id, out var pt) ? pt : parent.Name;
            }
        }
        var customer = R(o, "new_uslugazleconaprzez");
        var contact = customer == null ? null : await ContactAsync(customer.Id);
        var city = R(o, "new_miejscowosc")?.Name ?? "";
        var postal = R(o, "new_kodpocztowy")?.Name ?? "";
        var street = R(o, "new_ulica")?.Name ?? "";
        var row = await MapOrderAsync(o, culture, tr);
        var infos = await QueryAsync("new_z", new[] { "new_informacjawysanado" },
            q => q.Criteria.AddCondition("new_informacjawysanadofirmid",
                ConditionOperator.Equal, id));
        var names = new JsonArray();
        foreach (var info in infos)
            if (R(info, "new_informacjawysanado")?.Name is { Length: > 0 } n) names.Add(n);
        string Fmt(DateTime? d) => d?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? null!;
        return new JsonObject
        {
            ["issueDescription"] = row.IssueDescription,
            ["startDateTime"] = row.Start == null ? null : Fmt(row.Start),
            ["endDateTime"] = row.End == null ? null : Fmt(row.End),
            ["serviceGroupName"] = parentName,
            ["serviceGroupId"] = parentId.ToString(),
            ["serviceName"] = svc != null && tr.TryGetValue(svc.Id, out var st) ? st : svc?.Name,
            ["serviceProvidersNames"] = names,
            ["photos"] = new JsonArray((await PhotosAsync(id)).Select(p => (JsonNode)p).ToArray()),
            ["rating"] = O(o, "new_zadowoleniezuslugi"),
            ["serviceRealizeOpinion"] = null,
            ["statusCode"] = O(o, "statuscode") ?? 0,
            ["acceptedBy"] = null, ["acceptedById"] = null,
            ["serviceAddress"] = city.Length > 0 && postal.Length > 0 && street.Length > 0
                ? $"{postal} {city}, {street}" : null,
            ["customerName"] = contact == null ? null
                : $"{S(contact, "lastname")} {S(contact, "firstname")}",
            ["customerId"] = customer?.Id.ToString(),
        };
    }
    public async Task<Guid> RegisterServiceAsync(RegisterServiceRequest r, Guid userCrmId)
    {
        var subjectId = Guid.Parse(r.ServiceId ?? Guid.Empty.ToString());
        var subject = await OneAsync("subject", new[] { "title" },
            q => q.Criteria.AddCondition("subjectid", ConditionOperator.Equal, subjectId));
        var city = r.City; var street = r.Street; var postal = r.PostalCode;
        Guid cityId = await GetOrCreateNamedAsync("new_miejscowosc", city);
        Guid postalId = await GetOrCreateNamedAsync("new_kodpocztowy", postal);
        double? lat = r.Lat, lng = r.Lng;
        if (r.PlaceType == "100000001")
        {
            var me = await ContactAsync(userCrmId);
            street = me == null ? street : R(me, "new_ulica")?.Name;
            cityId = me == null ? cityId : R(me, "new_miejscowosc")?.Id ?? cityId;
            postalId = me == null ? postalId : R(me, "new_kodpocztowy")?.Id ?? postalId;
            lng = Dbl(me == null ? null : S(me, "new_lnggeo"));
            lat = Dbl(me == null ? null : S(me, "new_latgeo"));
        }
        Guid streetId = await GetOrCreateNamedAsync("new_ulica", street);
        var e = new Entity("new_zlecenieuslugi");
        e["new_rodzajuslugi"] = new EntityReference("subject", subjectId);
        if (!string.IsNullOrEmpty(r.CountryId) && Guid.TryParse(r.CountryId, out var countryId))
            e["new_panstwo"] = new EntityReference("new_panstwo", countryId);
        e["new_name"] = subject == null ? null : S(subject, "title");
        e["new_uslugazleconaprzez"] = new EntityReference("contact", userCrmId);
        e["new_usugaprzyjetaprzez"] = new EntityReference("contact", userCrmId);
        if (streetId != Guid.Empty) e["new_ulica"] = new EntityReference("new_ulica", streetId);
        if (cityId != Guid.Empty) e["new_miejscowosc"] = new EntityReference("new_miejscowosc", cityId);
        if (postalId != Guid.Empty) e["new_kodpocztowy"] = new EntityReference("new_kodpocztowy", postalId);
        e["new_numer"] = r.Number;
        e["statuscode"] = new OptionSetValue(1);
        e["new_potwierdzenieprzyjeciazlecenia"] = false;
        e["new_lnggeo"] = lng?.ToString(CultureInfo.InvariantCulture);
        e["new_latgeo"] = lat?.ToString(CultureInfo.InvariantCulture);
        e["new_typlokalicacji"] = new OptionSetValue(int.Parse(r.PlaceType!));
        if (DateTime.TryParse(r.StartDateTime, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var start))
            e["new_datarozpoczeciazlecenia"] = start.ToUniversalTime();
        if (DateTime.TryParse(r.EndDateTime, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var end))
            e["new_datazakonczeniazlecenia"] = end.ToUniversalTime();
        var orderId = await Svc.CreateAsync(e);
        await Svc.CreateAsync(new Entity("annotation")
        {
            ["objecttypecode"] = "new_zlecenieuslugi",
            ["subject"] = "Opis problemu",
            ["notetext"] = r.IssueDescription,
            ["objectid"] = new EntityReference("new_zlecenieuslugi", orderId),
        });
        foreach (var photo in r.Photos ?? new())
            if (!string.IsNullOrEmpty(photo))
                await Svc.CreateAsync(new Entity("annotation")
                {
                    ["objecttypecode"] = "new_zlecenieuslugi",
                    ["objectid"] = new EntityReference("new_zlecenieuslugi", orderId),
                    ["documentbody"] = photo,
                    ["filename"] = Guid.NewGuid() + ".jpg",
                    ["mimetype"] = "image/jpeg",
                });
        foreach (var provider in r.ServiceProviders ?? new())
        {
            if (!Guid.TryParse(provider, out var providerContactId)) continue;
            var account = await AccountByContactAsync(providerContactId);
            if (account == null) continue;
            var provided = await OneAsync("new_swiadczona_usuga", new[] { "new_klient" }, q =>
            {
                q.Criteria.AddCondition("new_klient", ConditionOperator.Equal, account.Id);
                q.Criteria.AddCondition("new_swiadczona_usluga", ConditionOperator.Equal, subjectId);
            });
            if (provided == null) continue;
            await Svc.CreateAsync(new Entity("new_z")
            {
                ["new_name"] = "Informacja o zgłoszeniu",
                ["new_osobazglaszajaca"] = new EntityReference("contact", userCrmId),
                ["new_informacjawysanadofirmid"] = new EntityReference("new_zlecenieuslugi", orderId),
                ["statuscode"] = new OptionSetValue(1),
                ["new_informacjawysanado"] = new EntityReference("account", account.Id),
            });
        }
        return orderId;
    }
    public async Task<List<JsonObject>> PromotionRecipientsAsync(Guid providerId, double radiusKm, int? max)
    {
        var provider = await ContactAsync(providerId);
        var pLat = Dbl(provider == null ? null : S(provider, "new_latgeo"));
        var pLng = Dbl(provider == null ? null : S(provider, "new_lnggeo"));
        if (pLat == null || pLng == null) return new();
        var contacts = await QueryAsync("contact",
            new[] { "firstname", "lastname", "new_miejscowosc", "new_latgeo", "new_lnggeo" }, q =>
            {
                q.Criteria.AddCondition("contactid", ConditionOperator.NotEqual, providerId);
                q.Criteria.AddCondition("new_latgeo", ConditionOperator.NotNull);
                q.Criteria.AddCondition("new_lnggeo", ConditionOperator.NotNull);
            });
        var result = new List<(double Dist, JsonObject Obj)>();
        foreach (var c in contacts)
        {
            var lat = Dbl(S(c, "new_latgeo")); var lng = Dbl(S(c, "new_lnggeo"));
            if (lat == null || lng == null) continue;
            var dist = MarketplaceUtil.HaversineKm(pLat.Value, pLng.Value, lat.Value, lng.Value);
            if (dist > Math.Max(0, radiusKm)) continue;
            result.Add((Math.Round(dist, 1), new JsonObject
            {
                ["id"] = c.Id.ToString(),
                ["displayName"] = string.Join(" ", new[] { S(c, "firstname"), S(c, "lastname") }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                ["city"] = R(c, "new_miejscowosc")?.Name ?? "",
                ["distanceKilometers"] = Math.Round(dist, 1),
            }));
        }
        var ordered = result.OrderBy(x => x.Dist).Select(x => x.Obj);
        if (max is > 0) ordered = ordered.Take(max.Value);
        return ordered.ToList();
    }
    public async Task<List<OrderRow>> ClientOrdersAsync(Guid userId, string kind, string culture)
    {
        var orders = await QueryAsync("new_zlecenieuslugi", OrderCols, q =>
        {
            q.Criteria.AddCondition("new_uslugazleconaprzez", ConditionOperator.Equal, userId);
            q.AddOrder("new_datarozpoczeciazlecenia", OrderType.Descending);
            switch (kind)
            {
                case "accepted":
                    q.Criteria.AddCondition("new_firmaprzyjmujacazlecenie", ConditionOperator.NotNull);
                    q.Criteria.AddCondition("new_potwierdzenieprzyjeciazlecenia", ConditionOperator.Equal, true);
                    q.Criteria.AddCondition("statuscode", ConditionOperator.Equal, 1);
                    break;
                case "completed":
                    q.Criteria.AddCondition("new_firmaprzyjmujacazlecenie", ConditionOperator.NotNull);
                    q.Criteria.AddCondition("new_potwierdzenieprzyjeciazlecenia", ConditionOperator.Equal, true);
                    q.Criteria.AddCondition("statuscode", ConditionOperator.Equal, 100000000);
                    break;
                default: // pending: legacy also includes payment-started orders
                    q.Criteria.AddCondition("new_potwierdzenieprzyjeciazlecenia", ConditionOperator.Equal, false);
                    q.Criteria.AddCondition("statuscode", ConditionOperator.Equal, 1);
                    var or = new FilterExpression(LogicalOperator.Or);
                    or.AddCondition("new_firmaprzyjmujacazlecenie", ConditionOperator.Null);
                    or.AddCondition("new_rozpoczeta_platnosc", ConditionOperator.Equal, true);
                    q.Criteria.AddFilter(or);
                    break;
            }
        });
        var tr = await TranslationsAsync(culture);
        var rows = new List<OrderRow>();
        foreach (var o in orders) rows.Add(await MapOrderAsync(o, culture, tr));
        return rows;
    }
    private async Task<Guid> ProviderAccountIdAsync(Guid userId) =>
        (await AccountByContactAsync(userId))?.Id ?? Guid.Empty;
    public async Task<List<OrderRow>> ProviderOrdersAsync(Guid userId, string kind, string culture)
    {
        var accountId = await ProviderAccountIdAsync(userId);
        var me = await ContactAsync(userId);
        var geo = (Dbl(me == null ? null : S(me, "new_latgeo")),
                   Dbl(me == null ? null : S(me, "new_lnggeo")));
        List<Entity> orders;
        if (kind == "pending")
        {
            var infos = await QueryAsync("new_z",
                new[] { "new_informacjawysanadofirmid", "new_potwierdzenieprzyjecia" }, q =>
                {
                    q.Criteria.AddCondition("new_informacjawysanado", ConditionOperator.Equal, accountId);
                    q.Criteria.AddCondition("statuscode", ConditionOperator.Equal, 1);
                });
            orders = new List<Entity>();
            foreach (var info in infos)
            {
                var orderId = R(info, "new_informacjawysanadofirmid")?.Id;
                if (orderId == null) continue;
                var o = await OneAsync("new_zlecenieuslugi", OrderCols, q =>
                    q.Criteria.AddCondition("new_zlecenieuslugid", ConditionOperator.Equal, orderId.Value));
                if (o == null || O(o, "statuscode") != 1
                    || Bl(o, "new_potwierdzenieprzyjeciazlecenia") == true) continue;
                var confirmed = Bl(info, "new_potwierdzenieprzyjecia");
                if (confirmed == null) continue;
                if (confirmed == true && Bl(o, "new_rozpoczeta_platnosc") != true) continue;
                orders.Add(o);
            }
        }
        else
        {
            orders = await QueryAsync("new_zlecenieuslugi", OrderCols, q =>
            {
                q.Criteria.AddCondition("new_firmaprzyjmujacazlecenie", ConditionOperator.Equal, accountId);
                q.Criteria.AddCondition("new_potwierdzenieprzyjeciazlecenia", ConditionOperator.Equal, true);
                q.Criteria.AddCondition("statuscode", ConditionOperator.Equal,
                    kind == "completed" ? 100000000 : 1);
                q.AddOrder("new_datarozpoczeciazlecenia", OrderType.Descending);
            });
        }
        var tr = await TranslationsAsync(culture);
        var rows = new List<OrderRow>();
        foreach (var o in orders.OrderByDescending(x =>
                     x.GetAttributeValue<DateTime?>("new_datarozpoczeciazlecenia")))
            rows.Add(await MapOrderAsync(o, culture, tr, geo,
                await PaymentRequiredAsync(userId, R(o, "new_panstwo"))));
        return rows;
    }
    public async Task<OrderRow?> ProviderOrderDetailsAsync(Guid userId, Guid id, string kind, string culture)
    {
        var rows = await ProviderOrdersAsync(userId, kind, culture);
        return rows.FirstOrDefault(x => x.Id == id);
    }
    private async Task<Entity?> OrderAsync(Guid id) => await OneAsync("new_zlecenieuslugi",
        OrderCols, q => q.Criteria.AddCondition("new_zlecenieuslugid", ConditionOperator.Equal, id));
    private async Task<Entity?> OrderInfoAsync(Guid accountId, Guid orderId) =>
        await OneAsync("new_z", new[] { "new_potwierdzenieprzyjecia", "new_osobazglaszajaca", "statuscode" }, q =>
        {
            q.Criteria.AddCondition("new_informacjawysanado", ConditionOperator.Equal, accountId);
            q.Criteria.AddCondition("new_informacjawysanadofirmid", ConditionOperator.Equal, orderId);
        });
    private async Task UpdateAsync(string entity, Guid id, params (string, object?)[] fields)
    {
        var e = new Entity(entity, id);
        foreach (var (name, value) in fields) e[name] = value;
        await Svc.UpdateAsync(e);
    }
    public async Task<MarketplaceOp> AcceptOrderAsync(Guid userId, Guid id)
    {
        var accountId = await ProviderAccountIdAsync(userId);
        var info = await OrderInfoAsync(accountId, id);
        var order = await OrderAsync(id);
        if (info == null || order == null) return new(false, "258");
        if (O(info, "statuscode") == 100000000) return new(false, "259");
        if (Bl(info, "new_potwierdzenieprzyjecia") == true
            || Bl(order, "new_potwierdzenieprzyjeciazlecenia") == true) return new(false, "260");
        if (O(order, "statuscode") is 100000000 or 100000001) return new(false, "258");
        await UpdateAsync("new_z", info.Id, ("new_potwierdzenieprzyjecia", true));
        await UpdateAsync("new_zlecenieuslugi", id,
            ("new_firmaprzyjmujacazlecenie", new EntityReference("account", accountId)),
            ("new_rozpoczeta_platnosc", true),
            ("new_potwierdzenieprzyjeciazlecenia", true));
        var others = await QueryAsync("new_z", new[] { "new_potwierdzenieprzyjecia" }, q =>
            q.Criteria.AddCondition("new_informacjawysanadofirmid", ConditionOperator.Equal, id));
        foreach (var other in others.Where(x => Bl(x, "new_potwierdzenieprzyjecia") != true))
            await UpdateAsync("new_z", other.Id, ("statuscode", new OptionSetValue(100000000)));
        if (!await PaymentRequiredAsync(userId, R(order, "new_panstwo")))
            await MarkOrderAsPaidAsync(id);
        return new(true, null, R(info, "new_osobazglaszajaca")?.Id);
    }
    public async Task MarkOrderAsPaidAsync(Guid id) =>
        await UpdateAsync("new_zlecenieuslugi", id, ("new_potwierdzenieprzyjeciazlecenia", true));
    public async Task<MarketplaceOp> RejectOrderAsync(Guid userId, Guid id)
    {
        var accountId = await ProviderAccountIdAsync(userId);
        var info = await OrderInfoAsync(accountId, id);
        if (info == null) return new(false, "258");
        if (O(info, "statuscode") == 100000000) return new(false, "259");
        var order = await OrderAsync(id);
        if (order == null || O(order, "statuscode") is 100000000 or 100000001)
            return new(false, "258");
        await UpdateAsync("new_z", info.Id, ("statuscode", new OptionSetValue(100000000)));
        var active = await QueryAsync("new_z", new[] { "statuscode" }, q =>
        {
            q.Criteria.AddCondition("new_informacjawysanadofirmid", ConditionOperator.Equal, id);
            q.Criteria.AddCondition("statuscode", ConditionOperator.NotEqual, 100000000);
        });
        if (active.Count == 0)
            await UpdateAsync("new_zlecenieuslugi", id,
                ("statuscode", new OptionSetValue(100000002))); // rejected by all
        return new(true);
    }
    public async Task<JsonObject?> OrderAcceptCostAsync(Guid userId)
    {
        var account = await AccountByContactAsync(userId);
        var priceLevel = account == null ? null : R(account, "new_cennik");
        if (priceLevel == null) return null;
        var levels = await QueryAsync("productpricelevel",
            new[] { "productid", "amount", "transactioncurrencyid" },
            q => q.Criteria.AddCondition("pricelevelid", ConditionOperator.Equal, priceLevel.Id));
        foreach (var level in levels)
        {
            var product = R(level, "productid");
            if (product?.Name != "Akceptacja zlecenia usługi") continue;
            var amount = level.GetAttributeValue<Money>("amount")?.Value ?? 0;
            var currency = R(level, "transactioncurrencyid");
            string? iso = null;
            if (currency != null)
            {
                var cur = await OneAsync("transactioncurrency", new[] { "isocurrencycode" },
                    q => q.Criteria.AddCondition("transactioncurrencyid",
                        ConditionOperator.Equal, currency.Id));
                iso = cur == null ? null : S(cur, "isocurrencycode");
            }
            // Legacy JSON (camelCase): price = round(amount,2)*100, currency.
            return new JsonObject { ["price"] = Math.Round(amount, 2) * 100, ["currency"] = iso };
        }
        return null;
    }
    public async Task<MarketplaceOp> CloseOrderAsync(Guid userId, Guid id)
    {
        var o = await OrderAsync(id);
        if (o == null || R(o, "new_uslugazleconaprzez")?.Id != userId
            || Bl(o, "new_potwierdzenieprzyjeciazlecenia") != true
            || R(o, "new_firmaprzyjmujacazlecenie") == null
            || O(o, "statuscode") is 100000000 or 100000001) return new(false, "039");
        await UpdateAsync("new_zlecenieuslugi", id,
            ("statuscode", new OptionSetValue(100000000)),
            ("new_datazamknieciazlecenia", DateTime.UtcNow));
        var account = await OneAsync("account", new[] { "primarycontactid" },
            q => q.Criteria.AddCondition("accountid", ConditionOperator.Equal,
                R(o, "new_firmaprzyjmujacazlecenie")!.Id));
        return new(true, null, account == null ? null : R(account, "primarycontactid")?.Id);
    }
    public async Task<MarketplaceOp> DeletePendingOrderAsync(Guid userId, Guid id)
    {
        var o = await OrderAsync(id);
        if (o == null || R(o, "new_uslugazleconaprzez")?.Id != userId
            || Bl(o, "new_potwierdzenieprzyjeciazlecenia") == true
            || O(o, "statuscode") is 100000000 or 100000001) return new(false, "039");
        await UpdateAsync("new_zlecenieuslugi", id,
            ("statuscode", new OptionSetValue(100000001)));
        var infos = await QueryAsync("new_z", new[] { "statuscode" }, q =>
            q.Criteria.AddCondition("new_informacjawysanadofirmid", ConditionOperator.Equal, id));
        foreach (var info in infos)
            await UpdateAsync("new_z", info.Id, ("statuscode", new OptionSetValue(100000000)));
        return new(true);
    }
    public async Task<MarketplaceOp> SetDatesAsync(Guid userId, Guid id, DateTime start,
        DateTime? end, string? issue)
    {
        var o = await OrderAsync(id);
        if (o == null || R(o, "new_uslugazleconaprzez")?.Id != userId
            || Bl(o, "new_potwierdzenieprzyjeciazlecenia") == true
            || O(o, "statuscode") != 1) return new(false, "039");
        await UpdateAsync("new_zlecenieuslugi", id,
            ("new_datarozpoczeciazlecenia", start), ("new_datazakonczeniazlecenia", end));
        var note = await OneAsync("annotation", new[] { "notetext" }, q =>
        {
            q.Criteria.AddCondition("objectid", ConditionOperator.Equal, id);
            q.Criteria.AddCondition("objecttypecode", ConditionOperator.Equal, "new_zlecenieuslugi");
            q.Criteria.AddCondition("subject", ConditionOperator.Equal, "Opis problemu");
        });
        if (note == null)
            await Svc.CreateAsync(new Entity("annotation")
            {
                ["objecttypecode"] = "new_zlecenieuslugi", ["notetext"] = issue,
                ["subject"] = "Opis problemu",
                ["objectid"] = new EntityReference("new_zlecenieuslugi", id),
            });
        else if (issue == null) await Svc.DeleteAsync("annotation", note.Id);
        else await UpdateAsync("annotation", note.Id, ("notetext", issue));
        return new(true);
    }
    public async Task<MarketplaceOp> SetOpinionAsync(Guid userId, Guid id, int rating, string? opinion)
    {
        var o = await OrderAsync(id);
        if (o == null || O(o, "statuscode") != 100000000) return new(false, "039");
        var existing = await OneAsync("new_opiniaklienta", new[] { "new_name" },
            q => q.Criteria.AddCondition("new_zlecenieuslugi", ConditionOperator.Equal, id));
        if (existing != null) return new(false, "253");
        var customer = R(o, "new_uslugazleconaprzez");
        var company = R(o, "new_firmaprzyjmujacazlecenie");
        var opinionId = await Svc.CreateAsync(new Entity("new_opiniaklienta")
        {
            ["new_zlecenieuslugi"] = new EntityReference("new_zlecenieuslugi", id),
            ["new_poziomzadowolenia"] = MarketplaceUtil.ToCrmRating(rating) is int v
                ? new OptionSetValue(v) : null,
            ["new_firma"] = company == null ? null : new EntityReference("account", company.Id),
            ["new_name"] = customer?.Name,
            ["new_kontakt"] = customer == null ? null : new EntityReference("contact", customer.Id),
        });
        await Svc.CreateAsync(new Entity("annotation")
        {
            ["objecttypecode"] = "new_opiniaklienta", ["notetext"] = opinion,
            ["objectid"] = new EntityReference("new_opiniaklienta", opinionId),
        });
        Guid? provider = null;
        if (company != null)
        {
            var account = await OneAsync("account", new[] { "primarycontactid" },
                q => q.Criteria.AddCondition("accountid", ConditionOperator.Equal, company.Id));
            provider = account == null ? null : R(account, "primarycontactid")?.Id;
        }
        return new(true, null, provider);
    }
    public async Task<MarketplaceOp> RegisterDeviceAsync(Guid contactId, DeviceRequest d)
    {
        var existing = await OneAsync("new_urzadzenia", new[] { "statuscode" }, q =>
        {
            q.Criteria.AddCondition("new_kontakt", ConditionOperator.Equal, contactId);
            q.Criteria.AddCondition("new_handle", ConditionOperator.Equal, d.Handle);
        });
        if (d.IsActive)
        {
            if (existing != null)
            {
                if (O(existing, "statuscode") != 1)
                    await UpdateAsync("new_urzadzenia", existing.Id,
                        ("statuscode", new OptionSetValue(1)));
            }
            else await Svc.CreateAsync(new Entity("new_urzadzenia")
            {
                ["new_kontakt"] = new EntityReference("contact", contactId),
                ["new_idurzadzenia"] = d.DeviceId,
                ["new_systemoperacyjny"] = new OptionSetValue(d.Platform!.Value),
                ["new_handle"] = d.Handle,
                ["statuscode"] = new OptionSetValue(1),
            });
        }
        else if (existing != null && O(existing, "statuscode") == 1)
            await UpdateAsync("new_urzadzenia", existing.Id,
                ("statuscode", new OptionSetValue(100000000)));
        return new(true);
    }
    public async Task<MarketplaceOp> DeleteDeviceAsync(Guid contactId, string deviceId)
    {
        var existing = await OneAsync("new_urzadzenia", new[] { "statuscode" }, q =>
        {
            q.Criteria.AddCondition("new_kontakt", ConditionOperator.Equal, contactId);
            q.Criteria.AddCondition("new_idurzadzenia", ConditionOperator.Equal, deviceId);
            q.Criteria.AddCondition("statuscode", ConditionOperator.Equal, 1);
        });
        if (existing == null) return new(false, "279");
        await UpdateAsync("new_urzadzenia", existing.Id,
            ("statuscode", new OptionSetValue(100000000)));
        return new(true);
    }
    private static JsonObject DeviceJson(Entity e) => new()
    {
        ["deviceId"] = S(e, "new_idurzadzenia"), ["handle"] = S(e, "new_handle"),
        ["platform"] = O(e, "new_systemoperacyjny") ?? 0, ["isActive"] = O(e, "statuscode") == 1,
    };
    public async Task<List<JsonObject>> DevicesForUserAsync(Guid? contactId)
    {
        if (contactId == null) return new();
        var rows = await QueryAsync("new_urzadzenia",
            new[] { "new_handle", "new_idurzadzenia", "new_systemoperacyjny", "statuscode" }, q =>
            {
                q.Criteria.AddCondition("new_kontakt", ConditionOperator.Equal, contactId.Value);
                q.Criteria.AddCondition("statuscode", ConditionOperator.Equal, 1);
            });
        return rows.Select(DeviceJson).ToList();
    }
    public async Task<List<JsonObject>> DevicesForOrderAsync(Guid orderId)
    {
        var infos = await QueryAsync("new_z", new[] { "new_informacjawysanado" },
            q => q.Criteria.AddCondition("new_informacjawysanadofirmid",
                ConditionOperator.Equal, orderId));
        var result = new List<JsonObject>();
        foreach (var info in infos)
        {
            var accountId = R(info, "new_informacjawysanado")?.Id;
            if (accountId == null) continue;
            var account = await OneAsync("account", new[] { "primarycontactid" },
                q => q.Criteria.AddCondition("accountid", ConditionOperator.Equal, accountId.Value));
            var contactId = account == null ? null : R(account, "primarycontactid")?.Id;
            result.AddRange(await DevicesForUserAsync(contactId));
        }
        return result;
    }
    // Legacy RegisterApiRepository.InsertContact: skip phones already in CRM,
    // get-or-create street (new_adres) / postal code (new_kodpocztowy), country
    // matched by dialling prefix contained in the phone, insert only when a
    // country matched, then link the provided service. Two legacy bugs are
    // not reproduced: the provided-service row referenced the wrong entity
    // logical name for the service and was never saved (no SaveChanges after
    // AddObject), so it could never take effect.
    public async Task<int> InsertContactsAsync(List<PlaceContact> contacts, Guid serviceId)
    {
        var countries = await QueryAsync("new_panstwo",
            new[] { "new_prefix", "new_kodpanstwa" });
        var inserted = 0;
        foreach (var item in contacts)
        {
            if (string.IsNullOrWhiteSpace(item.Phone)
                || string.IsNullOrWhiteSpace(item.Name)) continue;
            var existing = await OneAsync("contact", new[] { "mobilephone" },
                q => q.Criteria.AddCondition("mobilephone",
                    ConditionOperator.Equal, item.Phone));
            if (existing != null) continue;
            var country = countries.FirstOrDefault(c =>
                R(c, "new_prefix")?.Name is { Length: > 0 } prefix
                && item.Phone.Contains(prefix));
            if (country == null) continue; // legacy: no country, no insert
            var name = item.Name.Substring(0,
                item.Name.Length < 50 ? item.Name.Length : 49);
            var contact = new Entity("contact")
            {
                ["middlename"] = "",
                ["telephone1"] = item.Phone,
                ["mobilephone"] = item.Phone,
                ["new_kodweryfikacjisms"] = null,
                ["firstname"] = name,
                ["lastname"] = name,
                ["new_latgeo"] = item.Lat,
                ["new_lnggeo"] = item.Lng,
                ["new_kraj"] = new EntityReference("new_panstwo", country.Id),
            };
            var streetId = await GetOrCreateNamedAsync("new_adres", item.Street);
            if (streetId != Guid.Empty)
                contact["new_ulica"] = new EntityReference("new_adres", streetId);
            var postalId = await GetOrCreateNamedAsync("new_kodpocztowy", item.PostalCode);
            if (postalId != Guid.Empty)
                contact["new_kodpocztowy"] =
                    new EntityReference("new_kodpocztowy", postalId);
            var contactId = await Svc.CreateAsync(contact);
            await Svc.CreateAsync(new Entity("new_swiadczona_usuga")
            {
                ["new_klient"] = new EntityReference("contact", contactId),
                ["new_swiadczona_usluga"] = new EntityReference("subject", serviceId),
            });
            inserted++;
        }
        return inserted;
    }
    public async Task<List<string>> PhotosAsync(Guid orderId)
    {
        // Legacy GetPhotos source is a broken symlink in GitHub; annotations
        // store base64 JPEG in documentbody, returned as-is (verify live).
        var rows = await QueryAsync("annotation", new[] { "documentbody" }, q =>
        {
            q.Criteria.AddCondition("objectid", ConditionOperator.Equal, orderId);
            q.Criteria.AddCondition("objecttypecode", ConditionOperator.Equal, "new_zlecenieuslugi");
            q.Criteria.AddCondition("documentbody", ConditionOperator.NotNull);
        });
        return rows.Select(r => S(r, "documentbody")).Where(x => !string.IsNullOrEmpty(x))
            .Select(x => x!).ToList();
    }
}

// In-memory fallback only (dev/tests), like stage 2/3 repositories.
public class InMemoryMarketplaceRepository : IMarketplaceRepository
{
    public List<CountryRow> Countries { get; } = new();
    public List<(Guid, string?)> SubjectRows { get; } = new();
    public List<OrderRow> ClientOrderRows { get; } = new();
    public List<OrderRow> ProviderOrderRows { get; } = new();
    public List<PlaceContact> InsertedContacts { get; } = new();
    public Task<List<CountryRow>> CountriesAsync() => Task.FromResult(Countries);
    public Task<bool> CountryExistsAsync(Guid id) => Task.FromResult(Countries.Any(x => x.Id == id));
    public Task<Guid?> CountryIdByCodeAsync(string? code) =>
        Task.FromResult(Countries.FirstOrDefault(x => x.CountryCode == code)?.Id);
    public Task<List<(Guid, string?)>> SubjectsAsync(Guid? p, string c, bool t) => Task.FromResult(SubjectRows);
    public Task<List<(Guid, string?)>> AllServiceTypesAsync(string c) => Task.FromResult(SubjectRows);
    public Task<List<(int?, string?)>> OptionSetAsync(string e, string a) =>
        Task.FromResult(new List<(int?, string?)>());
    public Task<JsonObject?> ServiceProviderAsync(Guid u, string c) => Task.FromResult<JsonObject?>(null);
    public Task<List<JsonObject>> OpinionsAsync(Guid u) => Task.FromResult(new List<JsonObject>());
    public Task<List<CompanyRow>> CompaniesAsync(Guid u, Guid s, double? lat, double? lng,
        string p, List<(int?, string?)> d) => Task.FromResult(new List<CompanyRow>());
    public Task<JsonObject?> ServiceRequestAsync(Guid id, string c) => Task.FromResult<JsonObject?>(null);
    public Task<Guid> RegisterServiceAsync(RegisterServiceRequest r, Guid u) => Task.FromResult(Guid.NewGuid());
    public Task<List<JsonObject>> PromotionRecipientsAsync(Guid p, double r, int? m) =>
        Task.FromResult(new List<JsonObject>());
    public Task<List<OrderRow>> ClientOrdersAsync(Guid u, string k, string c) => Task.FromResult(ClientOrderRows);
    public Task<List<OrderRow>> ProviderOrdersAsync(Guid u, string k, string c) => Task.FromResult(ProviderOrderRows);
    public Task<OrderRow?> ProviderOrderDetailsAsync(Guid u, Guid id, string k, string c) =>
        Task.FromResult(ProviderOrderRows.FirstOrDefault(x => x.Id == id));
    public Task<MarketplaceOp> AcceptOrderAsync(Guid u, Guid id) => Task.FromResult(new MarketplaceOp(true));
    public Task<MarketplaceOp> RejectOrderAsync(Guid u, Guid id) => Task.FromResult(new MarketplaceOp(true));
    public Task MarkOrderAsPaidAsync(Guid id) => Task.CompletedTask;
    public Task<JsonObject?> OrderAcceptCostAsync(Guid u) => Task.FromResult<JsonObject?>(null);
    public Task<MarketplaceOp> CloseOrderAsync(Guid u, Guid id) => Task.FromResult(new MarketplaceOp(true));
    public Task<MarketplaceOp> DeletePendingOrderAsync(Guid u, Guid id) => Task.FromResult(new MarketplaceOp(true));
    public Task<MarketplaceOp> SetDatesAsync(Guid u, Guid id, DateTime s, DateTime? e, string? i) =>
        Task.FromResult(new MarketplaceOp(true));
    public Task<MarketplaceOp> SetOpinionAsync(Guid u, Guid id, int r, string? o) =>
        Task.FromResult(new MarketplaceOp(true));
    public Task<MarketplaceOp> RegisterDeviceAsync(Guid c, DeviceRequest d) => Task.FromResult(new MarketplaceOp(true));
    public Task<MarketplaceOp> DeleteDeviceAsync(Guid c, string d) => Task.FromResult(new MarketplaceOp(true));
    public Task<List<JsonObject>> DevicesForUserAsync(Guid? c) => Task.FromResult(new List<JsonObject>());
    public Task<List<JsonObject>> DevicesForOrderAsync(Guid o) => Task.FromResult(new List<JsonObject>());
    public Task<List<string>> PhotosAsync(Guid o) => Task.FromResult(new List<string>());
    public Task<string?> UserCountryIdAsync(Guid c) => Task.FromResult<string?>(null);
    public Task<int> InsertContactsAsync(List<PlaceContact> contacts, Guid serviceId)
    {
        var inserted = 0;
        foreach (var contact in contacts)
        {
            if (InsertedContacts.Any(x => x.Phone == contact.Phone)) continue;
            InsertedContacts.Add(contact);
            inserted++;
        }
        return Task.FromResult(inserted);
    }
}

// Legacy Google geocoding + Places (config key GoogleAPIkey, same name).
// GetServiceData: Places nearby-search (radius 5000, types=<service name
// lower-cased>, pagetoken paging) then place details per result, building
// the ContactModel list InsertContact consumes.
public class MarketplaceGoogle
{
    private readonly HttpClient _http; private readonly LegacyConfig _cfg;
    public MarketplaceGoogle(HttpClient http, LegacyConfig cfg) { _http = http; _cfg = cfg; }
    public record Geo(double Lat, double Lng, string? City, string? Street,
        string? PostalCode, string? Number, string? CountryCode);
    private async Task<Geo?> GeocodeAsync(string query)
    {
        if (_cfg.GoogleApiKey == null) return null;
        try
        {
            var url = "https://maps.googleapis.com/maps/api/geocode/json?key="
                + Uri.EscapeDataString(_cfg.GoogleApiKey) + "&" + query;
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
            var results = doc.RootElement.GetProperty("results");
            if (results.GetArrayLength() == 0) return null;
            var first = results[0];
            var loc = first.GetProperty("geometry").GetProperty("location");
            string? Comp(string type, bool shortName = false)
            {
                foreach (var c in first.GetProperty("address_components").EnumerateArray())
                    if (c.GetProperty("types").EnumerateArray().Any(t => t.GetString() == type))
                        return c.GetProperty(shortName ? "short_name" : "long_name").GetString();
                return null;
            }
            return new Geo(loc.GetProperty("lat").GetDouble(), loc.GetProperty("lng").GetDouble(),
                Comp("locality"), Comp("route"), Comp("postal_code"),
                Comp("street_number"), Comp("country", true));
        }
        catch { return null; }
    }
    public Task<Geo?> ForwardAsync(string? city, string? street, string? postalCode) =>
        GeocodeAsync("address=" + Uri.EscapeDataString($"{street} {postalCode} {city}"));
    public Task<Geo?> ReverseAsync(double lat, double lng) => GeocodeAsync(
        "latlng=" + lat.ToString(CultureInfo.InvariantCulture) + ","
        + lng.ToString(CultureInfo.InvariantCulture));

    // Legacy ServiceController.GetServiceData(serviceName, lat, lng).
    // Best-effort: any Google failure yields the contacts gathered so far
    // (legacy let the exception fail GetServiceProviders; the provider list
    // must not depend on Places being up).
    public async Task<List<PlaceContact>> PlacesAsync(string? serviceName,
        double lat, double lng)
    {
        var contacts = new List<PlaceContact>();
        if (_cfg.GoogleApiKey == null || string.IsNullOrWhiteSpace(serviceName))
            return contacts;
        var seenPhones = new HashSet<string>();
        string? nextToken = null;
        // Places returns at most 3 pages (60 results); legacy paged on
        // next_page_token the same way.
        for (var page = 0; page < 3; page++)
        {
            List<string> placeIds;
            try
            {
                var url = "https://maps.googleapis.com/maps/api/place/nearbysearch/json?key="
                    + Uri.EscapeDataString(_cfg.GoogleApiKey)
                    + "&location=" + lat.ToString(CultureInfo.InvariantCulture)
                    + "," + lng.ToString(CultureInfo.InvariantCulture)
                    + "&radius=5000&types="
                    + Uri.EscapeDataString(serviceName.Trim().ToLowerInvariant())
                    + "&pagetoken=" + Uri.EscapeDataString(nextToken ?? "");
                using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
                var root = doc.RootElement;
                placeIds = root.TryGetProperty("results", out var results)
                    && results.ValueKind == JsonValueKind.Array
                    ? results.EnumerateArray()
                        .Select(r => r.TryGetProperty("place_id", out var id)
                            ? id.GetString() : null)
                        .Where(id => !string.IsNullOrEmpty(id))
                        .Select(id => id!).ToList()
                    : new List<string>();
                nextToken = root.TryGetProperty("next_page_token", out var token)
                    ? token.GetString() : null;
            }
            catch { break; }
            foreach (var placeId in placeIds)
            {
                var contact = await PlaceDetailsAsync(placeId);
                if (contact != null && seenPhones.Add(contact.Phone))
                    contacts.Add(contact);
            }
            if (string.IsNullOrEmpty(nextToken)) break;
        }
        return contacts;
    }

    private async Task<PlaceContact?> PlaceDetailsAsync(string placeId)
    {
        try
        {
            var url = "https://maps.googleapis.com/maps/api/place/details/json?key="
                + Uri.EscapeDataString(_cfg.GoogleApiKey!)
                + "&placeid=" + Uri.EscapeDataString(placeId);
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
            if (!doc.RootElement.TryGetProperty("result", out var result))
                return null;
            string? Str(string name) => result.TryGetProperty(name, out var v)
                && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            var name = Str("name");
            var phone = Str("international_phone_number")
                ?? Str("formatted_phone_number");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
                return null; // InsertContact keys on phone; nameless rows unusable
            string? Comp(string type)
            {
                if (!result.TryGetProperty("address_components", out var comps)
                    || comps.ValueKind != JsonValueKind.Array) return null;
                foreach (var c in comps.EnumerateArray())
                    if (c.TryGetProperty("types", out var types)
                        && types.EnumerateArray().Any(t => t.GetString() == type))
                        return c.TryGetProperty("long_name", out var v)
                            ? v.GetString() : null;
                return null;
            }
            var route = Comp("route");
            var number = Comp("street_number");
            var street = route == null ? null
                : number == null ? route : route + " " + number;
            double? pLat = null, pLng = null;
            if (result.TryGetProperty("geometry", out var geometry)
                && geometry.TryGetProperty("location", out var location))
            {
                if (location.TryGetProperty("lat", out var la)
                    && la.ValueKind == JsonValueKind.Number) pLat = la.GetDouble();
                if (location.TryGetProperty("lng", out var lo)
                    && lo.ValueKind == JsonValueKind.Number) pLng = lo.GetDouble();
            }
            return new PlaceContact(name.Trim(), phone.Trim(), street,
                Comp("postal_code"), Comp("locality"),
                (pLat ?? 0).ToString(CultureInfo.InvariantCulture),
                (pLng ?? 0).ToString(CultureInfo.InvariantCulture));
        }
        catch { return null; }
    }
}

// Legacy JSON shapes (Newtonsoft camelCase of the model properties).
public static class MarketplaceJson
{
    public static JsonArray Arr(IEnumerable<JsonObject> items) =>
        new(items.Select(x => (JsonNode)x).ToArray());
    public static JsonObject ClientPending(OrderRow o) => new()
    {
        ["id"] = o.Id.ToString(), ["startDateTime"] = MarketplaceUtil.LegacyDate(o.Start),
        ["endDateTime"] = MarketplaceUtil.LegacyDate(o.End), ["street"] = o.Street,
        ["postalCode"] = o.PostalCode, ["city"] = o.City, ["country"] = o.Country,
        ["serviceName"] = o.ServiceName, ["number"] = o.Number,
        ["issueDescription"] = o.IssueDescription,
    };
    public static JsonObject ClientAccepted(OrderRow o) => new()
    {
        ["id"] = o.Id.ToString(), ["startDateTime"] = MarketplaceUtil.LegacyDate(o.Start),
        ["endDateTime"] = MarketplaceUtil.LegacyDate(o.End), ["street"] = o.Street,
        ["postalCode"] = o.PostalCode, ["city"] = o.City, ["country"] = o.Country,
        ["serviceName"] = o.ServiceName, ["number"] = o.Number,
        ["serviceProvider"] = o.ServiceProvider,
    };
    public static JsonObject ClientCompleted(OrderRow o)
    {
        var j = ClientAccepted(o);
        j["rating"] = o.Rating; j["opinion"] = o.Opinion;
        j["closedDateTime"] = MarketplaceUtil.LegacyDate(o.Closed);
        return j;
    }
    public static JsonObject ProviderCompleted(OrderRow o) => new()
    {
        ["id"] = o.Id.ToString(), ["serviceName"] = o.ServiceName,
        ["startDateTime"] = MarketplaceUtil.LegacyDate(o.Start),
        ["endDateTime"] = MarketplaceUtil.LegacyDate(o.End),
        ["rating"] = o.Rating, ["opinion"] = o.Opinion, ["lat"] = o.Lat, ["lng"] = o.Lng,
    };
    public static JsonObject ProviderExt(OrderRow o) => new()
    {
        ["id"] = o.Id.ToString(), ["serviceName"] = o.ServiceName,
        ["startDateTime"] = MarketplaceUtil.LegacyDate(o.Start),
        ["endDateTime"] = MarketplaceUtil.LegacyDate(o.End),
        ["distanceToCustomer"] = o.Distance, ["street"] = o.Street, ["number"] = o.Number,
        ["postalCode"] = o.PostalCode, ["city"] = o.City, ["country"] = o.Country,
        ["lat"] = o.Lat, ["lng"] = o.Lng, ["phone"] = o.Phone, ["name"] = o.Name,
        ["lastname"] = o.Lastname, ["paymentStarted"] = o.PaymentStarted,
        ["isPaymentRequired"] = o.IsPaymentRequired,
    };
    public static JsonObject ProviderCompletedDetails(OrderRow o, List<string> photos) => new()
    {
        ["id"] = o.Id.ToString(), ["serviceName"] = o.ServiceName, ["rating"] = o.Rating,
        ["opinion"] = o.Opinion, ["lat"] = o.Lat, ["lng"] = o.Lng,
        ["closedDateTime"] = MarketplaceUtil.LegacyDate(o.Closed),
        ["distanceToCustomer"] = o.Distance, ["street"] = o.Street, ["number"] = o.Number,
        ["postalCode"] = o.PostalCode, ["city"] = o.City, ["country"] = o.Country,
        ["phone"] = o.Phone, ["name"] = o.Name, ["lastname"] = o.Lastname,
        ["issueDescription"] = o.IssueDescription,
        ["photos"] = new JsonArray(photos.Select(p => (JsonNode)p).ToArray()),
    };
    public static JsonObject ProviderPendingDetails(OrderRow o, List<string> photos) => new()
    {
        ["id"] = o.Id.ToString(), ["startDateTime"] = MarketplaceUtil.LegacyDate(o.Start),
        ["endDateTime"] = MarketplaceUtil.LegacyDate(o.End), ["street"] = o.Street,
        ["postalCode"] = o.PostalCode, ["city"] = o.City, ["country"] = o.Country,
        ["serviceName"] = o.ServiceName,
        ["photos"] = new JsonArray(photos.Select(p => (JsonNode)p).ToArray()),
        ["issueDescription"] = o.IssueDescription,
    };
    public static JsonObject ProviderAcceptedDetails(OrderRow o, List<string> photos)
    {
        var j = ProviderPendingDetails(o, photos);
        j["number"] = o.Number; j["name"] = o.Name; j["lastname"] = o.Lastname;
        j["emial"] = o.Email; // legacy typo, kept
        j["phone"] = o.Phone;
        return j;
    }
    public static JsonObject Company(CompanyRow c) => new()
    {
        ["id"] = c.Id.ToString(), ["name"] = c.Name, ["street"] = c.Street,
        ["city"] = c.City, ["postalCode"] = c.PostalCode, ["streetNr"] = c.StreetNr,
        ["country"] = c.Country, ["businessArea"] = c.BusinessArea,
        ["businessAreaValue"] = c.BusinessAreaValue, ["ratingsNumber"] = c.RatingsNumber,
        ["rating"] = c.Rating, ["description"] = c.Description,
        ["lat"] = c.Lat, ["lng"] = c.Lng, ["distance"] = c.Distance,
    };
}

public static class MarketplaceEndpoints
{
    private record Caller(TokenClaims Claims, Guid CrmId);
    private static async Task<JsonElement?> BodyAsync(HttpRequest req)
    {
        try
        {
            var el = await JsonSerializer.DeserializeAsync<JsonElement>(req.Body);
            return el.ValueKind == JsonValueKind.Object ? el : null;
        }
        catch { return null; }
    }
    private static IResult Err(string code) => ApiError.Bad(code, "Validation failed.");
    private static IResult OpErr(MarketplaceOp op) => Err(op.Code ?? "039");
    // Legacy: global ApiKeyAuthorize (401/503) + ApiAuthorize bearer (401/501),
    // Provider actions additionally require AccountType.ServiceProvider.
    private static async Task<(Caller?, IResult?)> AuthorizeAsync(HttpRequest req,
        LegacyConfig cfg, TokenService tokens, IMobileAccountRepository accounts,
        bool providerOnly = false)
    {
        if (!Auth.HasAppKey(req, cfg)) return (null, ApiError.ApiKeyUnauthorized());
        var claims = tokens.Validate(Auth.Bearer(req));
        if (claims == null) return (null, ApiError.TokenUnauthorized());
        if (providerOnly && claims.AccountTypeId
                != MarketplaceUtil.ServiceProviderAccountType.ToString())
            return (null, ApiError.TokenUnauthorized());
        var user = await accounts.FindByIdAsync(claims.UserId);
        if (user == null || !Guid.TryParse(user.UserIdCrm, out var crmId))
            return (null, Err("515")); // legacy GetPromotionRecipients code for missing user details
        return (new Caller(claims, crmId), null);
    }
    // Legacy: pushNotificationAdapter.SendPush(deviceRegistrations, message
    // [, action, id]) and Ok(new { sendPushResult, deviceRegistrations }).
    // Messages are the legacy resource texts (English values; localized
    // resources are still a documented gap). Sending never fails the request.
    private static async Task<JsonObject> PushShapeAsync(IPushSender push,
        List<JsonObject> devices, string message,
        PushActionType action = PushActionType.None, string? actionId = null)
    {
        var result = await push.SendPushAsync(
            devices.Select(PushDevice.FromJson).ToList(), message, action, actionId);
        return new JsonObject
        {
            ["sendPushResult"] = result.ToJson(),
            ["deviceRegistrations"] = MarketplaceJson.Arr(devices),
        };
    }
    public static void MapMarketplace(this WebApplication app)
    {
        // ---- Dictionaries (legacy: no ApiAuthorize, Api-Key only) ----
        app.MapGet("/api/Dictionaries/GetCountries", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var countries = await market.CountriesAsync();
            var claims = tokens.Validate(Auth.Bearer(req));
            if (claims != null)
            {
                var user = await accounts.FindByIdAsync(claims.UserId);
                if (user != null && Guid.TryParse(user.UserIdCrm, out var crmId))
                {
                    var countryId = await market.UserCountryIdAsync(crmId);
                    var idx = countries.FindIndex(x => x.Id.ToString() == countryId);
                    if (idx > 0) { var c = countries[idx]; countries.RemoveAt(idx); countries.Insert(0, c); }
                }
            }
            return Results.Json(MarketplaceJson.Arr(countries.Select(c => new JsonObject
            {
                ["id"] = c.Id.ToString(), ["name"] = c.Name, ["countryCode"] = c.CountryCode,
                ["areaCode"] = c.AreaCode, ["aiReceptionist"] = c.AiReceptionist,
            })));
        });
        app.MapGet("/api/Dictionaries/GetAllTypesServices", async (HttpRequest req, LegacyConfig cfg,
            IMarketplaceRepository market) =>
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var rows = await market.AllServiceTypesAsync(MarketplaceUtil.CultureOf(req));
            return Results.Json(MarketplaceJson.Arr(rows.Select(x => new JsonObject
                { ["serviceId"] = x.Item1.ToString(), ["name"] = x.Item2 })));
        });
        app.MapGet("/api/Dictionaries/GetFailureSubjects", async (HttpRequest req, LegacyConfig cfg,
            IMarketplaceRepository market) =>
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var rows = await market.SubjectsAsync(
                Guid.Parse("785d1889-63ef-e111-8c45-984be17c9a93"),
                MarketplaceUtil.CultureOf(req), false);
            return Results.Json(MarketplaceJson.Arr(rows.Select(x => new JsonObject
                { ["id"] = x.Item1.ToString(), ["title"] = x.Item2 })));
        });
        app.MapGet("/api/Dictionaries/GetDistanceArea", async (HttpRequest req, LegacyConfig cfg,
            IMarketplaceRepository market) =>
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var rows = await market.OptionSetAsync("account", "new_obszardzialalnosci");
            return Results.Json(MarketplaceJson.Arr(rows.Select(x => new JsonObject
                { ["id"] = x.Item1, ["value"] = x.Item2 })));
        });
        app.MapGet("/api/Dictionaries/GetAccountType", async (HttpRequest req, LegacyConfig cfg,
            IMarketplaceRepository market) =>
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var rows = await market.OptionSetAsync("contact", "new_stanowisko");
            return Results.Json(MarketplaceJson.Arr(rows
                .Where(x => x.Item1 is 100000009 or 100000006)
                .Select(x => new JsonObject { ["id"] = x.Item1, ["name"] = x.Item2 })));
        });
        app.MapGet("/api/Dictionaries/CreditCardType", async (HttpRequest req, LegacyConfig cfg,
            IMarketplaceRepository market) =>
        {
            if (!Auth.HasAppKey(req, cfg)) return ApiError.ApiKeyUnauthorized();
            var rows = await market.OptionSetAsync("po_creditcard", "po_type");
            return Results.Json(MarketplaceJson.Arr(rows.Select(x => new JsonObject
                { ["name"] = x.Item2, ["id"] = x.Item1 ?? 0 })));
        });

        // ---- Service (legacy class ApiAuthorize) ----
        app.MapGet("/api/Service/Test", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            return err ?? Results.Ok("Test");
        });
        app.MapPost("/api/Service/RegisterServiceRequest", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts,
            IMarketplaceRepository market, MarketplaceGoogle google, IPushSender push) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("175");
            var r = RegisterServiceRequest.Parse(body.Value);
            if (r.Validate() is string code) return Err(code);
            if (r.CountryId != null && Guid.TryParse(r.CountryId, out var countryId)
                && !await market.CountryExistsAsync(countryId)) return Err("257");
            if (r.PlaceType == "100000000" && (r.City ?? "").Length > 0
                && (r.Street ?? "").Length > 0 && (r.PostalCode ?? "").Length > 0)
            {
                var geo = await google.ForwardAsync(r.City, r.Street, r.PostalCode);
                if (geo == null) return Err("195");
                r = r with { Lat = geo.Lat, Lng = geo.Lng };
            }
            if (r.PlaceType == "100000002" && r.Lat != null && r.Lng != null)
            {
                var geo = await google.ReverseAsync(r.Lat.Value, r.Lng.Value);
                if (geo != null)
                    r = r with
                    {
                        City = geo.City ?? r.City, Street = geo.Street ?? r.Street,
                        PostalCode = geo.PostalCode ?? r.PostalCode, Number = geo.Number,
                        CountryId = (await market.CountryIdByCodeAsync(geo.CountryCode))?.ToString(),
                    };
            }
            if (!string.IsNullOrEmpty(r.PromotionValidUntil)
                && (!DateTime.TryParse(r.PromotionValidUntil, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var until)
                    || DateTime.UtcNow > until)) return Err("561");
            var orderId = await market.RegisterServiceAsync(r, caller!.CrmId);
            var shape = await PushShapeAsync(push,
                await market.DevicesForOrderAsync(orderId),
                "There is a new service request!",
                PushActionType.ProviderServicePending, orderId.ToString());
            shape["id"] = orderId.ToString(); // legacy anonymous { Id, sendPushResult, deviceRegistrations }
            return Results.Json(shape);
        });
        app.MapPost("/api/Service/GetServiceRequest", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var idText = JsonIn.S(body.Value, "serviceRequestId");
            if (string.IsNullOrEmpty(idText)) return Err("248");
            if (!Guid.TryParse(idText, out var id)) return Err("249");
            var result = await market.ServiceRequestAsync(id, MarketplaceUtil.CultureOf(req));
            return result == null ? Err("258") : Results.Json(result);
        });
        app.MapPost("/api/Service/GetServiceProvider", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var idText = JsonIn.S(body.Value, "userId");
            if (string.IsNullOrEmpty(idText)) return Err("207");
            if (!Guid.TryParse(idText, out var id)) return Err("208");
            var result = await market.ServiceProviderAsync(id, MarketplaceUtil.CultureOf(req));
            return result == null ? Err("214") : Results.Json(result);
        });
        app.MapPost("/api/Service/GetServiceProviderOpinions", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var idText = JsonIn.S(body.Value, "userId");
            if (string.IsNullOrEmpty(idText)) return Err("207");
            if (!Guid.TryParse(idText, out var id)) return Err("208");
            return Results.Json(MarketplaceJson.Arr(await market.OpinionsAsync(id)));
        });
        app.MapPost("/api/Service/GetServiceProviders", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts,
            IMarketplaceRepository market, MarketplaceGoogle google) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var r = GetCompaniesRequest.Parse(body.Value);
            if (r.Validate() is string code) return Err(code);
            var culture = MarketplaceUtil.CultureOf(req);
            var services = await market.AllServiceTypesAsync(culture);
            if (!services.Any(x => x.Item1 == Guid.Parse(r.ServiceId!))) return Err("236");
            double? lat = r.Lat, lng = r.Lng;
            if (r.PlaceType == "100000000")
            {
                var geo = await google.ForwardAsync(r.City, r.Street, r.PostalCode);
                if (geo == null) return Err("235");
                lat = geo.Lat; lng = geo.Lng;
            }
            // Legacy: when not "my location" (100000001), Google Places
            // nearby-search for the service around the resolved point and
            // InsertContact, before reading companies. Best-effort side
            // effect: a Places/CRM failure must not fail the provider list.
            if (r.PlaceType != "100000001" && lat != null && lng != null)
            {
                try
                {
                    var serviceName = services
                        .First(x => x.Item1 == Guid.Parse(r.ServiceId!)).Item2;
                    var places = await google.PlacesAsync(serviceName,
                        lat.Value, lng.Value);
                    if (places.Count > 0)
                        await market.InsertContactsAsync(places,
                            Guid.Parse(r.ServiceId!));
                }
                catch { /* side effect only; companies still returned */ }
            }
            var distances = await market.OptionSetAsync("account", "new_obszardzialalnosci");
            var companies = await market.CompaniesAsync(caller!.CrmId,
                Guid.Parse(r.ServiceId!), lat, lng, r.PlaceType!, distances);
            return Results.Json(MarketplaceJson.Arr(companies.Select(MarketplaceJson.Company)));
        });
        app.MapGet("/api/Service/GetServicesGroups", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var rows = await market.SubjectsAsync(
                Guid.Parse("E43D2DF3-DA6D-E511-80EA-3863BB35AF60"),
                MarketplaceUtil.CultureOf(req), true);
            return Results.Json(MarketplaceJson.Arr(rows.Select(x => new JsonObject
                { ["serviceGroupId"] = x.Item1.ToString(), ["name"] = x.Item2 })));
        });
        app.MapPost("/api/Service/GetServices", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var groupText = JsonIn.S(body.Value, "serviceGroupId");
            if (string.IsNullOrEmpty(groupText)) return Err("238");
            if (!Guid.TryParse(groupText, out var groupId)) return Err("239");
            var rows = await market.SubjectsAsync(groupId, MarketplaceUtil.CultureOf(req), true);
            return Results.Json(MarketplaceJson.Arr(rows.Select(x => new JsonObject
                { ["serviceId"] = x.Item1.ToString(), ["name"] = x.Item2 })));
        });
        // Legacy attribute route was /GetPromotionRecipients; conventional
        // /api/Service/... also mapped so either client path works.
        foreach (var path in new[] { "/api/Service/GetPromotionRecipients", "/GetPromotionRecipients" })
            app.MapGet(path, async (HttpRequest req, LegacyConfig cfg, TokenService tokens,
                IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            {
                var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
                if (err != null) return err;
                double.TryParse(req.Query["radius"], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var radius);
                if (!req.Query.ContainsKey("radius")) radius = 10;
                int? max = int.TryParse(req.Query["maxRecipients"], out var m) ? m : null;
                return Results.Json(MarketplaceJson.Arr(
                    await market.PromotionRecipientsAsync(caller!.CrmId, radius, max)));
            });

        // ---- Provider (legacy ApiAuthorize(AccountType.ServiceProvider)) ----
        async Task<IResult> ProviderList(HttpRequest req, LegacyConfig cfg, TokenService tokens,
            IMobileAccountRepository accounts, IMarketplaceRepository market, string kind)
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts, true);
            if (err != null) return err;
            var rows = await market.ProviderOrdersAsync(caller!.CrmId, kind,
                MarketplaceUtil.CultureOf(req));
            return Results.Json(MarketplaceJson.Arr(rows.Select(o => kind == "completed"
                ? MarketplaceJson.ProviderCompleted(o) : MarketplaceJson.ProviderExt(o))));
        }
        app.MapGet("/api/Provider/GetCompletedOrders", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ProviderList(req, cfg, tokens, accounts, market, "completed"));
        app.MapGet("/api/Provider/GetPendingOrders", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ProviderList(req, cfg, tokens, accounts, market, "pending"));
        app.MapGet("/api/Provider/GetAcceptedOrders", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ProviderList(req, cfg, tokens, accounts, market, "accepted"));
        async Task<IResult> ProviderDetails(HttpRequest req, LegacyConfig cfg, TokenService tokens,
            IMobileAccountRepository accounts, IMarketplaceRepository market, string kind)
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts, true);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            var row = await market.ProviderOrderDetailsAsync(caller!.CrmId, id.Value, kind,
                MarketplaceUtil.CultureOf(req));
            if (row == null) return Err("258");
            var photos = await market.PhotosAsync(id.Value);
            return Results.Json(kind switch
            {
                "completed" => MarketplaceJson.ProviderCompletedDetails(row, photos),
                "accepted" => MarketplaceJson.ProviderAcceptedDetails(row, photos),
                _ => MarketplaceJson.ProviderPendingDetails(row, photos),
            });
        }
        app.MapPost("/api/Provider/GetCompletedOrderDetails", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ProviderDetails(req, cfg, tokens, accounts, market, "completed"));
        app.MapPost("/api/Provider/GetAcceptedOrderDetails", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ProviderDetails(req, cfg, tokens, accounts, market, "accepted"));
        app.MapPost("/api/Provider/GetPendingOrderDetails", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ProviderDetails(req, cfg, tokens, accounts, market, "pending"));
        app.MapPost("/api/Provider/AcceptOrder", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market,
            IPushSender push) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts, true);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            var op = await market.AcceptOrderAsync(caller!.CrmId, id.Value);
            return op.Ok ? Results.Json(await PushShapeAsync(push,
                    await market.DevicesForUserAsync(op.UserId),
                    "Provider accepted your service request"))
                : OpErr(op);
        });
        app.MapPost("/api/Provider/RejectOrder", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts, true);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            var op = await market.RejectOrderAsync(caller!.CrmId, id.Value);
            return op.Ok ? Results.NoContent() : OpErr(op);
        });
        app.MapPost("/api/Provider/MarkOrderAsPaid", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (_, err) = await AuthorizeAsync(req, cfg, tokens, accounts, true);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            await market.MarkOrderAsPaidAsync(id.Value);
            return Results.NoContent();
        });
        app.MapGet("/api/Provider/GetOrderAcceptCost", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts, true);
            if (err != null) return err;
            var cost = await market.OrderAcceptCostAsync(caller!.CrmId);
            return cost == null ? Results.Content("null", "application/json") : Results.Json(cost);
        });

        // ---- Client (legacy class ApiAuthorize) ----
        async Task<IResult> ClientList(HttpRequest req, LegacyConfig cfg, TokenService tokens,
            IMobileAccountRepository accounts, IMarketplaceRepository market, string kind)
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var rows = await market.ClientOrdersAsync(caller!.CrmId, kind,
                MarketplaceUtil.CultureOf(req));
            return Results.Json(MarketplaceJson.Arr(rows.Select(o => kind switch
            {
                "accepted" => MarketplaceJson.ClientAccepted(o),
                "completed" => MarketplaceJson.ClientCompleted(o),
                _ => MarketplaceJson.ClientPending(o),
            })));
        }
        app.MapGet("/api/Client/GetAcceptedOrders", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ClientList(req, cfg, tokens, accounts, market, "accepted"));
        app.MapGet("/api/Client/GetPendingOrders", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ClientList(req, cfg, tokens, accounts, market, "pending"));
        app.MapGet("/api/Client/GetCompletedOrders", (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
            ClientList(req, cfg, tokens, accounts, market, "completed"));
        app.MapPost("/api/Client/SetDatesAndIssueDescription", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens, IMobileAccountRepository accounts,
            IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            var startText = JsonIn.S(body.Value, "startDateTime");
            var endText = JsonIn.S(body.Value, "endDateTime");
            if (!DateTime.TryParse(startText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var start)) return Err("252");
            if (!DateTime.TryParse(endText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var end) || end <= start) return Err("202");
            var op = await market.SetDatesAsync(caller!.CrmId, id.Value,
                start.ToUniversalTime(), end.ToUniversalTime(),
                JsonIn.S(body.Value, "issueDescription"));
            return op.Ok ? Results.NoContent() : OpErr(op);
        });
        app.MapPost("/api/Client/SetOrderOpinion", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market,
            IPushSender push) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            var rating = JsonIn.I(body.Value, "rating");
            if (rating == null) return Err("254");
            if (rating is < 1 or > 5) return Err("255");
            var opinion = JsonIn.S(body.Value, "opinion");
            if (opinion == null) return Err("256");
            var op = await market.SetOpinionAsync(caller!.CrmId, id.Value, rating.Value, opinion);
            // Legacy message is the hard-coded "Great Service!".
            return op.Ok ? Results.Json(await PushShapeAsync(push,
                    await market.DevicesForUserAsync(op.UserId),
                    "Great Service!", PushActionType.ProviderServiceRating,
                    id.Value.ToString()))
                : OpErr(op);
        });
        app.MapPost("/api/Client/CloseOrder", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market,
            IPushSender push) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            var op = await market.CloseOrderAsync(caller!.CrmId, id.Value);
            return op.Ok ? Results.Json(await PushShapeAsync(push,
                    await market.DevicesForUserAsync(op.UserId),
                    "Client has closed order realized by you!"))
                : OpErr(op);
        });
        app.MapPost("/api/Client/DeletePendingOrder", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var id = JsonIn.GuidProp(body.Value, "id");
            if (id == null || id == Guid.Empty) return Err("168");
            var op = await market.DeletePendingOrderAsync(caller!.CrmId, id.Value);
            return op.Ok ? Results.NoContent() : OpErr(op);
        });
        // Client/TestPushing intentionally not ported (test-only push).

        // ---- Notifications device registration (legacy ApiAuthorize) ----
        app.MapPost("/api/Notifications/RegisterOrUpdateDevice", async (HttpRequest req,
            LegacyConfig cfg, TokenService tokens, IMobileAccountRepository accounts,
            IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var device = DeviceRequest.Parse(body.Value);
            if (device.Validate() is string code) return Err(code);
            var op = await market.RegisterDeviceAsync(caller!.CrmId, device);
            return op.Ok ? Results.NoContent() : OpErr(op);
        });
        app.MapPost("/api/Notifications/DeleteDevice", async (HttpRequest req, LegacyConfig cfg,
            TokenService tokens, IMobileAccountRepository accounts, IMarketplaceRepository market) =>
        {
            var (caller, err) = await AuthorizeAsync(req, cfg, tokens, accounts);
            if (err != null) return err;
            var body = await BodyAsync(req);
            if (body == null) return Err("502");
            var device = DeviceRequest.Parse(body.Value);
            if (device.ValidateBase() is string code) return Err(code);
            var op = await market.DeleteDeviceAsync(caller!.CrmId, device.DeviceId!);
            return op.Ok ? Results.NoContent() : OpErr(op);
        });
    }
}
