using System.Globalization;
using System.Text.Json;
using ServiceApp.MobileApi;
using Xunit;
namespace ServiceApp.MobileApi.Tests;
// Stage 4B: GetUserData legacy UserProfile contract (AccountController +
// AccountRepository.GetUserData + UserProfile.cs, Newtonsoft camelCase).
public class Stage4BUserProfileTests
{
    private static readonly Guid ContactId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid ServiceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static CrmUserProfile Full() => new(
        ContactId, "Pawel", "Karolak", "10",
        new CrmLookup(Guid.Parse("22222222-2222-2222-2222-222222222222"), "São Paulo"),
        new CrmLookup(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Brasil"),
        new CrmLookup(Guid.Parse("44444444-4444-4444-4444-444444444444"), "01310-100"),
        new CrmLookup(Guid.Parse("55555555-5555-5555-5555-555555555555"), "Av. Paulista"),
        "p@example.com", "+5511999999999", 100000006, "-23.5505", "-46.6333",
        true, "Price list BR", false, new byte[] { 1, 2, 3 }, true,
        new CrmCreditCard("4111111111111111", 3, 28, 100000000, "Visa"),
        "Empresa LTDA", "12345678000199", "Eletricista", 100000004, true,
        new List<CrmProvidedService> { new(ServiceId, "Eletricista") },
        new List<CrmApartment> { new(Guid.Parse("66666666-6666-6666-6666-666666666666"), "Apt 1", true) });
    private static CrmUserProfile Bare() => new(
        ContactId, "Ana", "Silva", null, null, null, null, null,
        "a@example.com", null, 100000009, null, "not-a-number",
        false, null, false, null, false, null,
        null, null, null, null, false,
        new List<CrmProvidedService>(), new List<CrmApartment>());

    [Fact] public void JsonFieldsOrderAndTypesMatchLegacyUserProfile() {
        var json = JsonSerializer.Serialize(UserProfileMapper.Build(Full(), "pt-BR"));
        using var doc = JsonDocument.Parse(json);
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(new[] {
            "userId","name","lastName","image","email","street","streetId","number",
            "postalCode","postalCodeId","city","cityId","country","countryId",
            "aiReceptionist","phone","companyName","nip","companyDescription",
            "accountType","accountName","companyBusinessAreaId","companyBusinessArea",
            "providedServices","creditCard","lng","lat","orderAcceptingFee",
            "priceList","convertBalance","apartments" }, names);
        var r = doc.RootElement;
        Assert.Equal(ContactId.ToString(), r.GetProperty("userId").GetString()); // CRM id, not SQL id
        Assert.Equal("100000006", r.GetProperty("accountType").GetString());
        Assert.Equal("Fornecedor", r.GetProperty("accountName").GetString());
        Assert.Equal("100000004", r.GetProperty("companyBusinessAreaId").GetString());
        Assert.Equal("20 km", r.GetProperty("companyBusinessArea").GetString());
        Assert.True(r.GetProperty("aiReceptionist").GetBoolean());
        Assert.Equal(-46.6333, r.GetProperty("lng").GetDouble(), 4);
        Assert.Equal(-23.5505, r.GetProperty("lat").GetDouble(), 4);
        Assert.Equal(Convert.ToBase64String(new byte[] { 1, 2, 3 }), r.GetProperty("image").GetString());
        var svc = r.GetProperty("providedServices")[0];
        Assert.Equal(ServiceId.ToString(), svc.GetProperty("serviceId").GetString());
        Assert.Equal("Eletricista", svc.GetProperty("name").GetString());
        var card = r.GetProperty("creditCard");
        Assert.Equal(new[] { "number", "expirationDate", "cardType" },
            card.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("1111", card.GetProperty("number").GetString());
        Assert.Equal("03-2028", card.GetProperty("expirationDate").GetString());
        Assert.Equal("Visa", card.GetProperty("cardType").GetString());
        var apt = r.GetProperty("apartments")[0];
        Assert.Equal(new[] { "id", "name", "role" }, apt.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("Tenant", apt.GetProperty("role").GetString());
    }
    [Fact] public void NullsAndEmptyCollectionsMatchLegacy() {
        var dto = UserProfileMapper.Build(Bare(), "en-US");
        Assert.Null(dto.ProvidedServices);      // no account/services -> null, not []
        Assert.Null(dto.CreditCard);
        Assert.Empty(dto.Apartments);           // always a list
        Assert.Null(dto.CompanyName); Assert.Null(dto.Nip);
        Assert.Null(dto.CompanyBusinessAreaId); Assert.Null(dto.CompanyBusinessArea);
        Assert.Null(dto.Image); Assert.Null(dto.Lat); Assert.Null(dto.Lng);
        Assert.Equal("Client", dto.AccountName);
        Assert.False(dto.AiReceptionist);
        var json = JsonSerializer.Serialize(dto);
        Assert.Contains("\"providedServices\":null", json);
        Assert.Contains("\"apartments\":[]", json);
        Assert.Contains("\"creditCard\":null", json);
    }
    [Fact] public void ServicesHiddenWithoutAccountAndOwnerRole() {
        var p = Bare() with {
            ProvidedServices = new List<CrmProvidedService> { new(ServiceId, "X") },
            Apartments = new List<CrmApartment> { new(Guid.NewGuid(), "Casa", false) } };
        var dto = UserProfileMapper.Build(p, "en-US");
        Assert.Null(dto.ProvidedServices); // legacy assigns only inside account != null
        Assert.Equal("Owner", dto.Apartments[0].Role);
    }
    [Fact] public void ShortCardNumberIsNullAndExpiryFormatIsLegacy() {
        var p = Full() with { CreditCard = new CrmCreditCard("123", 12, 5, 0, null) };
        var dto = UserProfileMapper.Build(p, "en-US");
        Assert.Null(dto.CreditCard!.Number);
        Assert.Equal("12-205", dto.CreditCard.ExpirationDate); // "{0:00}-20{1}" verbatim
        Assert.Null(dto.CreditCard.CardType); // no option-set label match
        var noNumber = UserProfileMapper.Build(Full() with {
            CreditCard = new CrmCreditCard(null, 1, 30, 0, "Visa") }, "en-US");
        Assert.Null(noNumber.CreditCard!.Number); // legacy NRE; here null
    }
    [Fact] public void AccountAndAreaNamesFollowCultureHeader() {
        Assert.Equal("Provider", UserProfileMapper.Build(Full(), "en-US").AccountName);
        Assert.Equal("Proveedor", UserProfileMapper.Build(Full(), "es-MX").AccountName);
        Assert.Equal("Wykonawca", UserProfileMapper.Build(Full(), "pl-PL").AccountName);
        Assert.Equal("Wykonawca", UserProfileMapper.Build(Full(), null).AccountName); // default resx
        Assert.Equal("Provider", UserProfileMapper.Build(Full(), "de-DE").AccountName); // no legacy resx: fallback, legacy crashed
        Assert.Equal("20公里", UserProfileMapper.Build(Full() with { CompanyBusinessArea = 100000004 }, "zh-CN").CompanyBusinessArea);
        Assert.Null(UserProfileMapper.Build(Full() with { AccountType = 123 }, "en-US").AccountName);
        Assert.Null(UserProfileMapper.Build(Full() with { AccountType = null }, "en-US").AccountName);
        Assert.Null(UserProfileMapper.Build(Full() with { CompanyBusinessArea = 999 }, "en-US").CompanyBusinessArea);
    }
    [Fact] public void CountryRenameOnlyForLegacyGuids() {
        var pl = Full() with { Country = new CrmLookup(
            Guid.Parse("9cdc67ba-acc5-e511-80fc-3863bb358fa8"), "Poland") };
        Assert.Equal("Polska", UserProfileMapper.Build(pl, "en-US").Country);
        var uk = Full() with { Country = new CrmLookup(
            Guid.Parse("87434b4d-1970-e511-80e0-3863bb34ba68"), "United Kingdom") };
        Assert.Equal("Wielka Brytania", UserProfileMapper.Build(uk, "pt-BR").Country);
        Assert.Equal("Brasil", UserProfileMapper.Build(Full(), "en-US").Country);
    }
    [Fact] public void CultureHeaderParsingMatchesLegacy() {
        Assert.Equal("en-US", LegacyCulture.FromHeader(null).Name);
        Assert.Equal("en-US", LegacyCulture.FromHeader("not-a-culture").Name);
        Assert.Equal("pt-BR", LegacyCulture.FromHeader("pt_BR").Name);
        Assert.Equal("es-MX", LegacyCulture.FromHeader("es-MX").Name);
        Assert.Null(LegacyCulture.ResourceLanguage(null));
        Assert.Equal("portuguese", LegacyCulture.ResourceLanguage("pt-BR"));
        Assert.Equal("english", LegacyCulture.ResourceLanguage("de-DE"));
    }
    [Fact] public void LanguageOptionMatchesLegacyIncludingSpanishOverride() {
        int Opt(string c) => LegacyCulture.LanguageOption(new CultureInfo(c));
        Assert.Equal(100000000, Opt("pl-PL"));
        Assert.Equal(100000001, Opt("en-US"));
        Assert.Equal(100000005, Opt("pt-BR"));
        Assert.Equal(100000006, Opt("pt-PT"));
        Assert.Equal(100000004, Opt("fr-FR"));
        Assert.Equal(100000014, Opt("es-MX")); // specific 100000017 overridden by any-"es"
        Assert.Equal(100000014, Opt("es-ES"));
        Assert.Equal(100000030, Opt("zh-CN"));
        Assert.Equal(100000027, Opt("ja-JP"));
        Assert.Equal(100000001, Opt("de-DE")); // default
    }
    [Fact] public void GetDoubleParsesDotAndComma() {
        Assert.Equal(-23.5505, LegacyCulture.GetDouble("-23.5505", new CultureInfo("pt-BR"))!.Value, 4);
        Assert.Equal(-23.5505, LegacyCulture.GetDouble("-23,5505", new CultureInfo("pt-BR"))!.Value, 4);
        Assert.Equal(-23.5505, LegacyCulture.GetDouble("-23,5505", new CultureInfo("en-US"))!.Value, 4);
        Assert.Equal("zh-CN", LegacyCulture.FromHeader("zh-CN").Name);
        Assert.Null(LegacyCulture.GetDouble(null, new CultureInfo("en-US")));
        Assert.Null(LegacyCulture.GetDouble("abc", new CultureInfo("en-US")));
    }
}
