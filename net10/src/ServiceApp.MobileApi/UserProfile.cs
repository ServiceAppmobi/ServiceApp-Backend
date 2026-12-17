using System.Globalization;
using System.Text.Json.Serialization;
namespace ServiceApp.MobileApi;
// Stage 4B: GET /api/Account/GetUserData, legacy parity.
// Legacy: AccountController.GetUserData -> LoggedUserDetails(token user id)
// -> AspNetUserDetails.UserIdCrm -> AccountRepository.GetUserData(contactId,
// Culture) -> UserProfileExtend, TranslateHelper.Translate, AutoMapper to
// UserProfile (drops Culture), CreditCard.CardType numeric -> po_creditcard
// po_type option-set label (LocalizedLabels[0]). JSON: Newtonsoft camelCase
// (WebApiConfig CamelCasePropertyNamesContractResolver), declaration order.
// Field names/order/types below pin that contract; nulls are emitted.
public sealed class UserProfileDto
{
    [JsonPropertyName("userId")] public string? UserId { get; init; }
    [JsonPropertyName("name")] public string? Name { get; init; }
    [JsonPropertyName("lastName")] public string? LastName { get; init; }
    [JsonPropertyName("image")] public string? Image { get; init; }
    [JsonPropertyName("email")] public string? Email { get; init; }
    [JsonPropertyName("street")] public string? Street { get; init; }
    [JsonPropertyName("streetId")] public string? StreetId { get; init; }
    [JsonPropertyName("number")] public string? Number { get; init; }
    [JsonPropertyName("postalCode")] public string? PostalCode { get; init; }
    [JsonPropertyName("postalCodeId")] public string? PostalCodeId { get; init; }
    [JsonPropertyName("city")] public string? City { get; init; }
    [JsonPropertyName("cityId")] public string? CityId { get; init; }
    [JsonPropertyName("country")] public string? Country { get; init; }
    [JsonPropertyName("countryId")] public string? CountryId { get; init; }
    [JsonPropertyName("aiReceptionist")] public bool AiReceptionist { get; init; }
    [JsonPropertyName("phone")] public string? Phone { get; init; }
    [JsonPropertyName("companyName")] public string? CompanyName { get; init; }
    [JsonPropertyName("nip")] public string? Nip { get; init; }
    [JsonPropertyName("companyDescription")] public string? CompanyDescription { get; init; }
    [JsonPropertyName("accountType")] public string? AccountType { get; init; }
    [JsonPropertyName("accountName")] public string? AccountName { get; init; }
    [JsonPropertyName("companyBusinessAreaId")] public string? CompanyBusinessAreaId { get; init; }
    [JsonPropertyName("companyBusinessArea")] public string? CompanyBusinessArea { get; init; }
    // Legacy: null unless the contact has an Account AND provided services.
    [JsonPropertyName("providedServices")] public List<ProvidedServiceDto>? ProvidedServices { get; init; }
    [JsonPropertyName("creditCard")] public CreditCardHeaderDto? CreditCard { get; init; }
    [JsonPropertyName("lng")] public double? Lng { get; init; }
    [JsonPropertyName("lat")] public double? Lat { get; init; }
    [JsonPropertyName("orderAcceptingFee")] public bool OrderAcceptingFee { get; init; }
    [JsonPropertyName("priceList")] public string? PriceList { get; init; }
    [JsonPropertyName("convertBalance")] public bool ConvertBalance { get; init; }
    // Legacy: always a list (GetApartmentsInfo), possibly empty.
    [JsonPropertyName("apartments")] public List<ApartmentInfoDto> Apartments { get; init; } = new();
}
public sealed class ProvidedServiceDto
{
    [JsonPropertyName("serviceId")] public Guid ServiceId { get; init; }
    [JsonPropertyName("name")] public string? Name { get; init; }
}
public sealed class CreditCardHeaderDto
{
    [JsonPropertyName("number")] public string? Number { get; init; }
    [JsonPropertyName("expirationDate")] public string? ExpirationDate { get; init; }
    [JsonPropertyName("cardType")] public string? CardType { get; init; }
}
public sealed class ApartmentInfoDto
{
    [JsonPropertyName("id")] public string? Id { get; init; }
    [JsonPropertyName("name")] public string? Name { get; init; }
    [JsonPropertyName("role")] public string? Role { get; init; }
}
// Raw CRM aggregate (DataverseData fills it, mapper is pure/testable).
public sealed record CrmLookup(Guid Id, string? Name);
public sealed record CrmCreditCard(string? Number, int ExpMonth, int ExpYear, int Type, string? TypeLabel);
public sealed record CrmProvidedService(Guid ServiceId, string? Name);
public sealed record CrmApartment(Guid Id, string? Name, bool IsTenant);
public sealed record CrmUserProfile(
    Guid ContactId, string? FirstName, string? LastName, string? Building,
    CrmLookup? City, CrmLookup? Country, CrmLookup? PostalCode, CrmLookup? Street,
    string? Email, string? MobilePhone, int? AccountType, string? LatGeo, string? LngGeo,
    bool OrderAcceptingFee, string? PriceListName, bool ConvertBalance, byte[]? EntityImage,
    bool AiReceptionist, CrmCreditCard? CreditCard,
    string? CompanyName, string? Nip, string? CompanyDescription, int? CompanyBusinessArea,
    bool HasAccount, List<CrmProvidedService> ProvidedServices, List<CrmApartment> Apartments);

public static class LegacyCulture
{
    public const string DefaultCulture = "en-US"; // TranslateHelper.DefaultCulture
    // ControllerCultureHelper.GetCultureFromRequest: "Culture" header, exact
    // known culture (retry with '_'->'-'), otherwise en-US.
    public static CultureInfo FromHeader(string? header)
    {
        if (string.IsNullOrWhiteSpace(header)) return new CultureInfo(DefaultCulture);
        foreach (var candidate in new[] { header.Trim(), header.Trim().Replace('_', '-') })
        {
            if (CultureInfo.GetCultures(CultureTypes.AllCultures)
                    .Any(c => string.Equals(c.Name, candidate, StringComparison.OrdinalIgnoreCase)))
                return new CultureInfo(candidate);
            // .NET on Linux omits some legacy Windows cultures (zh-CN) from
            // GetCultures although CultureInfo itself resolves them.
            try
            {
                var resolved = new CultureInfo(candidate);
                if (string.Equals(resolved.Name, candidate, StringComparison.OrdinalIgnoreCase)
                    && candidate.Contains('-'))
                    return resolved;
            }
            catch (CultureNotFoundException) { /* fall through to en-US */ }
        }
        return new CultureInfo(DefaultCulture);
    }
    // BaseRepository ctor: resource set chosen from the raw "culture" header
    // (Resource_<english name>); no header -> default Resource.resx, whose
    // AccountTypeName values are Polish. Returns null for that default.
    // Languages without a legacy resx (de/it/nl/...) crashed legacy with
    // MissingManifestResourceException; here they fall back to English.
    public static string? ResourceLanguage(string? header)
    {
        if (string.IsNullOrWhiteSpace(header)) return null;
        var english = FromHeader(header).EnglishName.Split('(')[0].Trim().ToLowerInvariant();
        return ProfileResources.Languages.Contains(english) ? english : "english";
    }
    // BaseRepository.GetLanguageOption, verbatim incl. the trailing
    // any-"es" / any-"zh" overrides (they win over the specific es-* values).
    public static int LanguageOption(CultureInfo culture)
    {
        var lang = culture.ToString().ToLowerInvariant().Replace('_', '-');
        var value = lang switch
        {
            "pl-pl" => 100000000, "en-us" or "en-gb" => 100000001,
            "es-es" => 100000003, "es-ve" => 100000014, "es-la" => 100000002,
            "fr-fr" or "fr-be" => 100000004, "pt-br" => 100000005, "pt-pt" => 100000006,
            "es-do" => 100000019, "es-ar" => 100000008, "es-uy" => 100000009,
            "es-py" => 100000010, "es-pe" => 100000011, "es-bo" => 100000012,
            "es-ec" => 100000013, "es-cl" => 100000015, "es-co" => 100000016,
            "es-mx" => 100000017, "es-gt" => 100000018,
            "jp-jp" or "ja-jp" => 100000027, "cn-cn" => 100000030,
            "ru-ru" => 100000028, "tr-tr" => 100000029, "es-us" => 100000026,
            _ => 100000001,
        };
        if (lang.Contains("es")) value = 100000014;
        if (lang.Contains("zh")) value = 100000030;
        return value;
    }
    // StringExtension.GetDouble: request culture, then en-US, then invariant.
    // (Legacy also forced NumberDecimalSeparator="," on the request culture.)
    public static double? GetDouble(string? value, CultureInfo culture)
    {
        // Legacy CRM geo was written with a comma decimal separator and read
        // back under the same culture; a dot value under pt-BR/pl-PL parsed
        // as thousands (-46.6333 -> -466333). Stage 3 writes invariant dot
        // values, so honour the separator actually present first.
        if (!string.IsNullOrWhiteSpace(value))
        {
            var v = value.Trim();
            if (v.Contains('.') && !v.Contains(',')
                && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var dot))
                return dot;
            if (v.Contains(',') && !v.Contains('.'))
            {
                var comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                comma.NumberFormat.NumberGroupSeparator = " ";
                if (double.TryParse(v, NumberStyles.Any, comma, out var c)) return c;
            }
        }
        var requestCulture = (CultureInfo)culture.Clone();
        requestCulture.NumberFormat.NumberDecimalSeparator = ",";
        if (double.TryParse(value, NumberStyles.Any, requestCulture, out var r)) return r;
        if (double.TryParse(value, NumberStyles.Any, CultureInfo.GetCultureInfo("en-US"), out r)) return r;
        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out r)) return r;
        return null;
    }
}
// AccountTypeName*/CompanyBusinessArea* from legacy App_GlobalResources
// Resource*.resx (only the keys GetUserData reads). Unknown key -> null,
// exactly like ResourceManager.GetString.
public static class ProfileResources
{
    private static readonly string[] Areas =
        { "1 km","2 km","5 km","10 km","20 km","50 km","100 km","200 km","500 km","1000 km","2000 km","5000 km","10000 km" };
    private static readonly string[] AreasZh =
        { "1公里","2公里","5公里","10公里","20公里","50公里","100公里","200公里","500公里","1000公里","2000公里","5000公里","10000公里" };
    // language -> (provider 100000006, client 100000009, areas)
    private static readonly Dictionary<string, (string, string, string[])> ByLanguage = new()
    {
        ["english"] = ("Provider", "Client", Areas),
        ["polish"] = ("Wykonawca", "Klient", Areas),
        ["french"] = ("Fournisseur", "Client", Areas),
        ["spanish"] = ("Proveedor", "Cliente", Areas),
        ["portuguese"] = ("Fornecedor", "Cliente", Areas),
        ["chinese"] = ("提供商", "客戶", AreasZh),
        ["turkish"] = ("sağlayan", "müşteri", Areas),
        ["russian"] = ("поставщик", "клиент", Areas),
        ["japanese"] = ("プロバイダ", "クライアント", Areas),
    };
    public static IReadOnlyCollection<string> Languages => ByLanguage.Keys;
    public static string? AccountTypeName(string? language, string? accountType)
    {
        var set = Set(language);
        return accountType switch { "100000006" => set.Item1, "100000009" => set.Item2, _ => null };
    }
    public static string? CompanyBusinessArea(string? language, string? areaId) =>
        int.TryParse(areaId, out var v) && v >= 100000000 && v < 100000000 + Areas.Length
            ? Set(language).Item3[v - 100000000] : null;
    // No header -> default Resource.resx (Polish values).
    private static (string, string, string[]) Set(string? language) =>
        language != null && ByLanguage.TryGetValue(language, out var s) ? s : ByLanguage["polish"];
}
public static class UserProfileMapper
{
    // TranslateHelper.Translate(UserProfileExtend): only these two country
    // GUIDs are renamed, from the default Dictionaries resx (Polish),
    // regardless of culture (satellites are Dictionaries_<language>, so the
    // culture lookup falls back to default).
    private static readonly Dictionary<string, string> CountryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["87434b4d-1970-e511-80e0-3863bb34ba68"] = "Wielka Brytania",
        ["9cdc67ba-acc5-e511-80fc-3863bb358fa8"] = "Polska",
    };
    public static UserProfileDto Build(CrmUserProfile p, string? cultureHeader)
    {
        var culture = LegacyCulture.FromHeader(cultureHeader);
        var language = LegacyCulture.ResourceLanguage(cultureHeader);
        var accountType = p.AccountType?.ToString(CultureInfo.InvariantCulture);
        var areaId = p.CompanyBusinessArea?.ToString(CultureInfo.InvariantCulture);
        var country = p.Country != null && CountryNames.TryGetValue(p.Country.Id.ToString(), out var renamed)
            ? renamed : p.Country?.Name;
        return new UserProfileDto
        {
            UserId = p.ContactId.ToString(),
            Name = p.FirstName, LastName = p.LastName,
            Image = p.EntityImage != null ? Convert.ToBase64String(p.EntityImage) : null,
            Email = p.Email,
            Street = p.Street?.Name, StreetId = p.Street?.Id.ToString(),
            Number = p.Building,
            PostalCode = p.PostalCode?.Name, PostalCodeId = p.PostalCode?.Id.ToString(),
            City = p.City?.Name, CityId = p.City?.Id.ToString(),
            Country = country, CountryId = p.Country?.Id.ToString(),
            AiReceptionist = p.AiReceptionist,
            Phone = p.MobilePhone,
            CompanyName = p.HasAccount ? p.CompanyName : null,
            Nip = p.HasAccount ? p.Nip : null,
            CompanyDescription = p.HasAccount ? p.CompanyDescription : null,
            AccountType = accountType,
            AccountName = accountType != null ? ProfileResources.AccountTypeName(language, accountType) : null,
            CompanyBusinessAreaId = p.HasAccount ? areaId : null,
            CompanyBusinessArea = p.HasAccount && areaId != null
                ? ProfileResources.CompanyBusinessArea(language, areaId) : null,
            ProvidedServices = p.HasAccount && p.ProvidedServices.Count > 0
                ? p.ProvidedServices.Select(s => new ProvidedServiceDto { ServiceId = s.ServiceId, Name = s.Name }).ToList()
                : null,
            CreditCard = p.CreditCard == null ? null : new CreditCardHeaderDto
            {
                // Legacy: last 4 chars, null when shorter than 4 (and NRE when
                // Number itself was null; here null stays null).
                Number = p.CreditCard.Number is { Length: >= 4 } n ? n[^4..] : null,
                ExpirationDate = string.Format(CultureInfo.InvariantCulture,
                    "{0:00}-20{1}", p.CreditCard.ExpMonth, p.CreditCard.ExpYear),
                CardType = p.CreditCard.TypeLabel,
            },
            Lng = LegacyCulture.GetDouble(p.LngGeo, culture),
            Lat = LegacyCulture.GetDouble(p.LatGeo, culture),
            OrderAcceptingFee = p.OrderAcceptingFee,
            PriceList = p.PriceListName,
            ConvertBalance = p.ConvertBalance,
            Apartments = p.Apartments.Select(a => new ApartmentInfoDto
            {
                Id = a.Id.ToString(), Name = a.Name,
                Role = a.IsTenant ? "Tenant" : "Owner",
            }).ToList(),
        };
    }
}
