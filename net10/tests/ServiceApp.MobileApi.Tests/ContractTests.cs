using Microsoft.Extensions.Configuration;
using ServiceApp.MobileApi;
using Xunit;
namespace ServiceApp.MobileApi.Tests;
// Contract tests pinning legacy behaviour the mobile apps depend on.
public class ContractTests
{
    private readonly PlanCatalog _catalog = new();
    [Fact] public void BrazilPlansMatchLegacy() {
        var p = _catalog.ForCountry("BR");
        Assert.Equal(3, p.Count);
        Assert.Equal(new[]{97m,197m,397m}, p.Select(x=>x.Amount).ToArray());
        Assert.All(p, x => Assert.Equal("BRL", x.Currency));
        Assert.Equal(new[]{100,300,800}, p.Select(x=>x.Minutes).ToArray());
    }
    [Fact] public void MexicoAndPolandPlans() {
        Assert.Equal(new[]{499m,999m,1999m}, _catalog.ForCountry("MX").Select(x=>x.Amount).ToArray());
        Assert.Equal(new[]{99m,199m,399m}, _catalog.ForCountry("PL").Select(x=>x.Amount).ToArray());
    }
    [Fact] public void ThreeLetterCountryNormalised() =>
        Assert.Equal(_catalog.ForCountry("BR"), _catalog.ForCountry("BRA"));
    [Fact] public void UnknownCountryFallsBackToWorldMid() =>
        Assert.All(_catalog.ForCountry("ZZ"), x => Assert.Equal("WORLD_MID", x.Region));
    [Fact] public void TenantRequiresPerTenantKey() {
        var store = new InMemoryTenantRepository();
        var t = store.ProvisionOrGetByOwner("user1");
        Assert.False(store.Authorize(t.TenantId, null));
        Assert.True(store.Authorize(t.TenantId, t.ApiKey));
    }
}

public class Stage2ContractTests
{
    private static TokenService Tokens() => new(new LegacyConfig(
        new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string,string?>{{"Api-Key","test-key"}}).Build()));
    [Fact] public void TokenRoundTripsAndExpiresAfter12Days() {
        var t = Tokens(); var now = DateTimeOffset.UtcNow;
        var token = t.Issue("u1","pawel","100000009",now);
        Assert.Equal("u1", t.Validate(token, now.AddDays(11))!.UserId);
        Assert.Null(t.Validate(token, now.AddDays(13)));
        Assert.Null(t.Validate(token + "x", now));
    }
    [Fact] public void TokenResponseHasLegacyFieldNames() {
        var r = Tokens().Response("u1","pawel","100000009");
        Assert.Equal("bearer", r["token_type"]!.GetValue<string>());
        Assert.Equal("1036800", r["expires_in"]!.GetValue<string>());
        Assert.NotNull(r["access_token"]); Assert.NotNull(r[".issued"]); Assert.NotNull(r[".expires"]);
        Assert.Equal("pawel", r["userName"]!.GetValue<string>());
    }
    [Fact] public void Iso3CountryCodesNormalised() {
        var c = new PlanCatalog();
        Assert.Equal(c.ForCountry("MX"), c.ForCountry("MEX"));
        Assert.Equal(c.ForCountry("PL"), c.ForCountry("POL"));
    }
    [Fact] public void TenantProvisionIsIdempotentPerOwner() {
        var repo = new InMemoryTenantRepository();
        var a = repo.ProvisionOrGetByOwner("u1"); var b = repo.ProvisionOrGetByOwner("u1");
        Assert.Equal(a.TenantId, b.TenantId);
        Assert.True(repo.Authorize(a.TenantId, a.ApiKey));
        Assert.False(repo.Authorize(a.TenantId, "wrong"));
    }
    [Fact] public void ConfigUsesLegacyKeyNames() {
        var cfg = new LegacyConfig(new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string,string?>{
                {"Api-Key","k"},{"SQL_CONNECTION_STRING","x"},{"CRM_CONNECTION_STRING","y"}}).Build());
        Assert.True(cfg.HasSql); Assert.True(cfg.HasDynamics); Assert.True(cfg.ValidateApiKey);
    }
}

public class Stage3ContractTests
{
    [Fact] public void LegacyIdentityHashVerifiesAndNewHashIsLegacyFormat() {
        var hash = LegacyPasswordHasher.Hash("Secret1!");
        var bytes = Convert.FromBase64String(hash);
        Assert.Equal(49, bytes.Length); Assert.Equal(0, bytes[0]); // legacy v2 marker
        Assert.True(LegacyPasswordHasher.Verify(hash, "Secret1!"));
        Assert.False(LegacyPasswordHasher.Verify(hash, "wrong"));
        Assert.False(LegacyPasswordHasher.Verify(null, "Secret1!"));
        Assert.False(LegacyPasswordHasher.Verify("not-base64!!", "Secret1!"));
    }
    [Fact] public void RegisterValidationKeepsLegacyCodes() {
        var ok = new RegisterRequest("pawel1","+34627193784","Secret1!","123456","Pawel","Karolak",
            "Street","1","12345","City","100000009",null,null,"p@example.com","en",Guid.Empty,null);
        Assert.Null(ok.Validate());
        Assert.Equal("074", (ok with { Login = "" }).Validate());
        Assert.Equal("076", (ok with { Login = "abc" }).Validate());
        Assert.Equal("078", (ok with { Phone = "abc" }).Validate());
        Assert.Equal("096", (ok with { Code = "123" }).Validate());
        Assert.Equal("261", (ok with { Email = "" }).Validate());
        Assert.Equal("262", (ok with { Email = "nope" }).Validate());
    }
    [Fact] public void SocialConfigKeysAreLegacyNames() {
        var cfg = new LegacyConfig(new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string,string?>{
                {"GoogleAudience","a,b"},{"FacebookAppId","1"},{"FacebookSecret","s"},
                {"AppleAudience","com.izarzadca.bepro"}}).Build());
        Assert.Equal(new[]{"a","b"}, cfg.Audiences("GoogleAudience","GoogleAppId").ToArray());
        Assert.Single(cfg.FacebookApps());
    }
}

public class Stage4AContractTests
{
    private static RegisterServiceRequest ValidOrder() => new(
        Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), "fix it", "Sao Paulo",
        "Rua A", "01310-100", "2026-12-20 10:00", "2026-12-20 12:00", "10", null,
        -23.5, -46.6, "100000000", null, new List<string>{Guid.NewGuid().ToString()}, null);
    [Fact] public void RegisterServiceValidationKeepsLegacyCodes() {
        Assert.Null(ValidOrder().Validate());
        Assert.Equal("176", (ValidOrder() with { PlaceType = "" }).Validate());
        Assert.Equal("177", (ValidOrder() with { PlaceType = "x" }).Validate());
        Assert.Equal("178", (ValidOrder() with { PlaceType = "5" }).Validate());
        Assert.Equal("179", (ValidOrder() with { CountryId = "" }).Validate());
        Assert.Equal("181", (ValidOrder() with { Street = "" }).Validate());
        Assert.Equal("196", (ValidOrder() with { StartDateTime = "nope" }).Validate());
        Assert.Equal("202", (ValidOrder() with { EndDateTime = "nope" }).Validate());
        Assert.Equal("203", (ValidOrder() with { ServiceProviders = new() }).Validate());
        Assert.Equal("204", (ValidOrder() with { ServiceProviders = new(){"x"} }).Validate());
        Assert.Equal("190", (ValidOrder() with { PlaceType = "100000002", Lng = null }).Validate());
        Assert.Equal("194", (ValidOrder() with { PlaceType = "100000002", Lat = 999 }).Validate());
        Assert.Equal("197", (ValidOrder() with { Photos = new(){"a","b","c","d"} }).Validate());
        Assert.Equal("200", (ValidOrder() with { Photos = new(){"aGVsbG8="} }).Validate());
    }
    [Fact] public void GetCompaniesAndDeviceValidationCodes() {
        var ok = new GetCompaniesRequest(Guid.NewGuid().ToString(), "", -23.5, -46.6,
            "100000002", "", "", "", "");
        Assert.Null(ok.Validate());
        Assert.Equal("168", (ok with { ServiceId = "" }).Validate());
        Assert.Equal("169", (ok with { ServiceId = "x" }).Validate());
        Assert.Equal("216", (ok with { PlaceType = "" }).Validate());
        Assert.Equal("234", (ok with { PlaceType = "9" }).Validate());
        Assert.Equal("229", (ok with { Lng = null }).Validate());
        Assert.Null(new DeviceRequest("d1", "handle", 100000001, true).Validate());
        Assert.Equal("276", new DeviceRequest("", "h", 100000001, true).Validate());
        Assert.Equal("277", new DeviceRequest("d", "", 100000001, true).Validate());
        Assert.Equal("278", new DeviceRequest("d", "h", 7, true).Validate());
    }
    [Fact] public void RatingAndLanguageMappingMatchLegacy() {
        Assert.Equal(5, MarketplaceUtil.FromCrmRating(100000004));
        Assert.Equal(0, MarketplaceUtil.FromCrmRating(100000005));
        Assert.Equal(-1, MarketplaceUtil.FromCrmRating(null));
        Assert.Equal(100000000, MarketplaceUtil.ToCrmRating(1));
        Assert.Equal(100000005, MarketplaceUtil.LanguageOption("pt-BR"));
        Assert.Equal(100000000, MarketplaceUtil.LanguageOption("pl-PL"));
        Assert.Equal(100000014, MarketplaceUtil.LanguageOption("es-MX")); // legacy all-Spanish override
        Assert.Equal(100000001, MarketplaceUtil.LanguageOption("de-DE"));
    }
    [Fact] public void OrderJsonShapesKeepLegacyFieldNames() {
        var o = new OrderRow(Guid.NewGuid(), "Plumber", "s1", "c1",
            new DateTime(2026,12,20,10,0,0), null, null, "Rua A", "10", "01310",
            "Sao Paulo", "Brazil", "leak", 5, "great", -23.5, -46.6, "1.2 km",
            "+55", "Ana", "Silva", "a@example.com", "FixCo", true, false, Guid.NewGuid(), 1);
        var pending = MarketplaceJson.ClientPending(o);
        Assert.Equal("leak", pending["issueDescription"]!.GetValue<string>());
        Assert.NotNull(pending["serviceName"]); Assert.NotNull(pending["number"]);
        var accepted = MarketplaceJson.ProviderAcceptedDetails(o, new List<string>{"abc"});
        Assert.Equal("a@example.com", accepted["emial"]!.GetValue<string>()); // legacy typo
        Assert.Equal("abc", accepted["photos"]![0]!.GetValue<string>());
        var ext = MarketplaceJson.ProviderExt(o);
        Assert.True(ext["paymentStarted"]!.GetValue<bool>());
        Assert.False(ext["isPaymentRequired"]!.GetValue<bool>());
        var completed = MarketplaceJson.ClientCompleted(o);
        Assert.Equal(5, completed["rating"]!.GetValue<int>());
    }
    [Fact] public async Task InMemoryMarketplaceRepositoryServesDictionaries() {
        var repo = new InMemoryMarketplaceRepository();
        repo.Countries.Add(new CountryRow(Guid.NewGuid(), "Brazil", "BR", "+55", true));
        var countries = await repo.CountriesAsync();
        Assert.Single(countries); Assert.True(countries[0].AiReceptionist);
        Assert.True(await repo.CountryExistsAsync(countries[0].Id));
    }
    [Fact] public void HaversineAndJpegChecks() {
        var km = MarketplaceUtil.HaversineKm(-23.5505, -46.6333, -23.5505, -46.6333);
        Assert.Equal(0, km, 3);
        Assert.True(MarketplaceUtil.HaversineKm(0, 0, 0, 1) is > 110 and < 112);
        Assert.True(MarketplaceUtil.IsJpeg(new byte[]{0xFF,0xD8,0x00,0xFF,0xD9}));
        Assert.False(MarketplaceUtil.IsJpeg(new byte[]{1,2,3,4}));
    }
}
