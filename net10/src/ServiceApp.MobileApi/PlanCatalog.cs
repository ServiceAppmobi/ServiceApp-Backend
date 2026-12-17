using System.Text.Json;
namespace ServiceApp.MobileApi;

public record Plan(string Region, string Tier, int Minutes, decimal Amount, string Currency, string PriceId);

public class PlanCatalog
{
    private readonly List<Plan> _plans;
    private static readonly Dictionary<string,string> CountryRegion = new()
    {
        ["BR"]="BR",["CA"]="CA",["CL"]="CL",["CO"]="CO",["GB"]="GB",["MX"]="MX",
        ["PE"]="PE",["PL"]="PL",["US"]="US",["UY"]="UY",
        ["AT"]="EU_WEST",["BE"]="EU_WEST",["DE"]="EU_WEST",["ES"]="EU_WEST",["FI"]="EU_WEST",
        ["FR"]="EU_WEST",["GR"]="EU_WEST",["IE"]="EU_WEST",["IT"]="EU_WEST",["LU"]="EU_WEST",
        ["MT"]="EU_WEST",["NL"]="EU_WEST",["PT"]="EU_WEST",["CY"]="EU_WEST",
        ["AL"]="EU_EAST",["BA"]="EU_EAST",["BG"]="EU_EAST",["BY"]="EU_EAST",["CZ"]="EU_EAST",
        ["EE"]="EU_EAST",["HR"]="EU_EAST",["HU"]="EU_EAST",["LT"]="EU_EAST",["LV"]="EU_EAST",
        ["MD"]="EU_EAST",["ME"]="EU_EAST",["MK"]="EU_EAST",["RO"]="EU_EAST",["RS"]="EU_EAST",
        ["SI"]="EU_EAST",["SK"]="EU_EAST",["UA"]="EU_EAST",
        ["BZ"]="LATAM_USD",["CR"]="LATAM_USD",["CU"]="LATAM_USD",["DO"]="LATAM_USD",
        ["GT"]="LATAM_USD",["HN"]="LATAM_USD",["HT"]="LATAM_USD",["JM"]="LATAM_USD",
        ["NI"]="LATAM_USD",["PA"]="LATAM_USD",["PR"]="LATAM_USD",["SV"]="LATAM_USD",
        ["TT"]="LATAM_USD",["BS"]="LATAM_USD",["BB"]="LATAM_USD",["AR"]="LATAM_USD",
        ["BO"]="LATAM_USD",["EC"]="LATAM_USD",["PY"]="LATAM_USD",["VE"]="LATAM_USD",
    };
    private static readonly Dictionary<string,string> Iso3 = new() {
        ["BRA"]="BR",["MEX"]="MX",["POL"]="PL",["USA"]="US",["GBR"]="GB",["CAN"]="CA",
        ["CHL"]="CL",["COL"]="CO",["PER"]="PE",["URY"]="UY",["DEU"]="DE",["ESP"]="ES",
        ["FRA"]="FR",["ITA"]="IT",["NLD"]="NL",["PRT"]="PT" };
    public PlanCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "plans.json");
        var json = File.ReadAllText(path);
        _plans = JsonSerializer.Deserialize<List<Plan>>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
    }
    public IReadOnlyList<Plan> ForCountry(string? country)
    {
        var code = (country ?? "").Trim().ToUpperInvariant();
        if (code.Length == 3) code = Iso3.TryGetValue(code, out var iso2) ? iso2 : code[..2];
        var region = CountryRegion.TryGetValue(code, out var r) ? r : "WORLD_MID";
        return _plans.Where(p => p.Region == region).OrderBy(p => p.Minutes).ToList();
    }
}
