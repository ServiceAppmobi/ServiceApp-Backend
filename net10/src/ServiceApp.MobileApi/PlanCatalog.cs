using System.Text.Json;
namespace ServiceApp.MobileApi;

public record Plan(string Region, string Tier, int Minutes, decimal Amount, string Currency, string PriceId);

// Authoritative catalog: the 42 EXISTING live Stripe monthly Prices
// (14 regions x starter/pro/scale, 100/300/800 minutes) in plans.json,
// verified identical to legacy ReceptionistStore.Plans on main.
// App plan Id "business" is the Stripe "Scale" tier. Price IDs are not secret.
public class PlanCatalog
{
    private readonly List<Plan> _plans;
    private static readonly HashSet<string> SpecificRegions = new()
        { "BR", "CA", "CL", "CO", "GB", "MX", "PE", "PL", "US", "UY" };
    private static readonly HashSet<string> EuWestCountries = new()
        { "AT", "BE", "DE", "ES", "FI", "FR", "GR", "IE", "IT", "LU", "MT", "NL", "PT", "CY" };
    private static readonly HashSet<string> EuEastCountries = new()
        { "AL", "BA", "BG", "BY", "CZ", "EE", "HR", "HU", "LT", "LV", "MD", "ME", "MK", "RO", "RS", "SI", "SK", "UA" };
    private static readonly HashSet<string> LatamUsdCountries = new()
        { "BZ", "CR", "CU", "DO", "GT", "HN", "HT", "JM", "NI", "PA", "PR", "SV", "TT", "BS", "BB",
          "AR", "BO", "EC", "PY", "VE" };
    // ISO 3166-1 alpha-3 -> alpha-2 for every country mapping to a price list.
    private static readonly Dictionary<string, string> Alpha3ToAlpha2 = new()
    {
        ["BRA"]="BR",["CAN"]="CA",["CHL"]="CL",["COL"]="CO",["GBR"]="GB",["MEX"]="MX",
        ["PER"]="PE",["POL"]="PL",["USA"]="US",["URY"]="UY",
        ["AUT"]="AT",["BEL"]="BE",["DEU"]="DE",["ESP"]="ES",["FIN"]="FI",["FRA"]="FR",
        ["GRC"]="GR",["IRL"]="IE",["ITA"]="IT",["LUX"]="LU",["MLT"]="MT",["NLD"]="NL",
        ["PRT"]="PT",["CYP"]="CY",
        ["ALB"]="AL",["BIH"]="BA",["BGR"]="BG",["BLR"]="BY",["CZE"]="CZ",["EST"]="EE",
        ["HRV"]="HR",["HUN"]="HU",["LTU"]="LT",["LVA"]="LV",["MDA"]="MD",["MNE"]="ME",
        ["MKD"]="MK",["ROU"]="RO",["SRB"]="RS",["SVN"]="SI",["SVK"]="SK",["UKR"]="UA",
        ["BLZ"]="BZ",["CRI"]="CR",["CUB"]="CU",["DOM"]="DO",["GTM"]="GT",["HND"]="HN",
        ["HTI"]="HT",["JAM"]="JM",["NIC"]="NI",["PAN"]="PA",["PRI"]="PR",["SLV"]="SV",
        ["TTO"]="TT",["BHS"]="BS",["BRB"]="BB",
        ["ARG"]="AR",["BOL"]="BO",["ECU"]="EC",["PRY"]="PY",["VEN"]="VE",
    };
    public PlanCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "plans.json");
        var json = File.ReadAllText(path);
        _plans = JsonSerializer.Deserialize<List<Plan>>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
    }
    public PlanCatalog(List<Plan> plans) => _plans = plans;

    public static string? NormalizeCountry(string? country)
    {
        if (string.IsNullOrWhiteSpace(country)) return null;
        var c = country.Trim().ToUpperInvariant();
        if (c.Length == 2 && c.All(char.IsLetter)) return c;
        if (c.Length == 3 && Alpha3ToAlpha2.TryGetValue(c, out var alpha2)) return alpha2;
        return null;
    }
    public static string RegionForCountry(string? country)
    {
        // No country supplied: BR, for back-compat with existing clients.
        if (string.IsNullOrWhiteSpace(country)) return "BR";
        var c = NormalizeCountry(country);
        if (c == null) return "WORLD_MID";
        if (SpecificRegions.Contains(c)) return c;
        if (EuWestCountries.Contains(c)) return "EU_WEST";
        if (EuEastCountries.Contains(c)) return "EU_EAST";
        if (LatamUsdCountries.Contains(c)) return "LATAM_USD";
        return "WORLD_MID";
    }
    public static List<string> LanguagesForRegion(string? region) =>
        (region ?? "").ToUpperInvariant() switch
        {
            "BR" => new() { "pt" },
            "CA" => new() { "en", "fr" },
            "CL" or "CO" or "MX" or "PE" or "UY" or "LATAM_USD" => new() { "es" },
            "PL" => new() { "pl" },
            "GB" => new() { "en" },
            "US" => new() { "en", "es" },
            "EU_WEST" => new() { "en", "de", "fr", "es", "it", "nl", "pt" },
            "EU_EAST" => new() { "en", "pl", "de" },
            _ => new() { "en" } // WORLD_MID
        };

    // Stage-1 shape, kept for existing callers/tests.
    public IReadOnlyList<Plan> ForCountry(string? country)
    {
        var code = (country ?? "").Trim().ToUpperInvariant();
        if (code.Length == 3) code = Alpha3ToAlpha2.TryGetValue(code, out var iso2) ? iso2 : code[..2];
        var region = RegionForCountry(string.IsNullOrWhiteSpace(code) ? "ZZ" : code);
        return _plans.Where(p => p.Region == region).OrderBy(p => p.Minutes).ToList();
    }

    private static ReceptionistPlanDto ToDto(Plan p, string? country) => new()
    {
        Id = p.Tier == "scale" ? "business" : p.Tier,
        Name = p.Tier switch { "starter" => "Starter", "pro" => "Pro", _ => "Business" },
        Tier = p.Tier,
        // Legacy field: only meaningful for BR; 0 elsewhere.
        PriceBrl = p.Region == "BR" ? (int)p.Amount : 0,
        Minutes = p.Minutes,
        StripePriceId = p.PriceId,
        Interval = "month",
        Country = country,
        Region = p.Region,
        Currency = p.Currency.ToLowerInvariant(),
        Amount = decimal.Parse(p.Amount.ToString("0.############################")),
        // CLP is zero-decimal in this catalog; elsewhere minor = amount*100.
        AmountMinor = p.Currency.Equals("CLP", StringComparison.OrdinalIgnoreCase)
            ? (long)p.Amount : (long)(p.Amount * 100m),
        Languages = LanguagesForRegion(p.Region)
    };

    // Legacy GET /api/billing/plans shape (default BR for back-compat).
    public List<ReceptionistPlanDto> PlansForCountry(string? country)
    {
        var region = RegionForCountry(country);
        var c = NormalizeCountry(country)
            ?? (string.IsNullOrWhiteSpace(country) ? "BR" : country.Trim().ToUpperInvariant());
        return _plans.Where(p => p.Region == region).OrderBy(p => p.Minutes)
            .Select(p => ToDto(p, c)).ToList();
    }
    public ReceptionistPlanDto? FindPlan(string? planId, string? country)
    {
        if (string.IsNullOrWhiteSpace(planId)) return null;
        var id = planId.Trim().ToLowerInvariant();
        if (id == "scale") id = "business";
        return PlansForCountry(country)
            .FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
    }
    public ReceptionistPlanDto? FindPlanByPriceId(string? priceId)
    {
        if (string.IsNullOrWhiteSpace(priceId)) return null;
        var plan = _plans.FirstOrDefault(p => string.Equals(p.PriceId, priceId, StringComparison.Ordinal));
        // Legacy CloneForCountry(plan, plan.Country): country only for
        // two-letter regions, null for EU_WEST/LATAM_USD/WORLD_MID etc.
        return plan == null ? null : ToDto(plan, plan.Region.Length == 2 ? plan.Region : null);
    }
}
