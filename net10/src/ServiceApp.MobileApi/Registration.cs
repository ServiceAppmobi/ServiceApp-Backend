using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ServiceApp.MobileApi;
// Legacy RegisterModel fields (exact JSON names apps send).
public record RegisterRequest(string? Login, string? Phone, string? Password, string? Code,
    string? Name, string? Surname, string? Street, string? Number, string? PostalCode,
    string? City, string? AccountType, double? Lng, double? Lat, string? Email,
    string? Culture, Guid CountryId, string? GuidValue)
{
    public static RegisterRequest Parse(JsonElement b)
    {
        string? S(string n) => b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()
            : b.TryGetProperty(n, out var v2) && v2.ValueKind == JsonValueKind.Number ? v2.ToString() : null;
        double? D(string n) => b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
        Guid.TryParse(S("countryId"), out var countryId);
        return new RegisterRequest(S("login"), S("phone"), S("password"), S("code"), S("name"),
            S("surname"), S("street") ?? "", S("number") ?? "", S("postalCode") ?? "", S("city") ?? "",
            S("accountType"), D("lng"), D("lat"), S("Email") ?? S("email"), S("culture"), countryId, S("guid"));
    }
    // Same validation order/codes as legacy IsRegisterModelValid (active checks).
    public string? Validate()
    {
        if (string.IsNullOrEmpty(Login)) return "074";
        if (Login.Length < 5 || Login.Length > 20) return "076";
        if (string.IsNullOrEmpty(Phone)) return "077";
        if (!Regex.IsMatch(Phone.Trim(), @"^\+?[0-9]+$")) return "078";
        if (Phone.Trim().Length < 9 || Phone.Trim().Length > 30) return "079";
        if (string.IsNullOrEmpty(Name)) return "084";
        if (Name.Trim().Length < 2 || Name.Trim().Length > 50) return "086";
        if (string.IsNullOrEmpty(Surname)) return "087";
        if (Surname.Trim().Length < 2 || Surname.Trim().Length > 200) return "089";
        if ((Street!.Length > 0 && Street.Length < 2) || Street.Length > 300) return "092";
        if ((PostalCode!.Length > 0 && PostalCode.Length < 5) || PostalCode.Length > 50) return "094";
        if (!string.IsNullOrEmpty(Code) && Code.Length != 6) return "096";
        if (City!.Length > 200) return "099";
        if (string.IsNullOrEmpty(AccountType)) return "100";
        if (string.IsNullOrWhiteSpace(Email)) return "261";
        if (!new EmailAddressAttribute().IsValid(Email)) return "262";
        if (Email.Length > 200) return "263";
        return null;
    }
}
