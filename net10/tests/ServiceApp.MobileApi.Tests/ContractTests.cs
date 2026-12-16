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
        var store = new TenantStore();
        var t = store.Provision("user1");
        var ctx = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        Assert.False(store.Authorize(t.TenantId, ctx.Request));
    }
}
