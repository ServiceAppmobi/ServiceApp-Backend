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
