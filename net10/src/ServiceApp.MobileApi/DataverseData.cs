using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
namespace ServiceApp.MobileApi;
// Real Dataverse wiring: same MicrosoftDynamicsCRM connection string legacy
// CrmServiceClient used. ServiceClient is a lazy singleton (thread-safe).
public class DataverseClientFactory : IDataverseClientFactory
{
    private readonly LegacyConfig _c; private ServiceClient? _client; private readonly object _lock = new();
    public DataverseClientFactory(LegacyConfig c) => _c = c;
    public bool IsConfigured => _c.HasDynamics;
    public ServiceClient Client => _client ?? Create();
    private ServiceClient Create()
    {
        lock (_lock) { return _client ??= new ServiceClient(_c.MicrosoftDynamicsCRM
            ?? throw new InvalidOperationException("MicrosoftDynamicsCRM is not configured.")); }
    }
}
public record CrmContact(Guid Id, string? Email, string? FirstName, string? LastName, int? AccountType, bool AiReceptionist);
public interface IDataverseRepository
{
    Task<CrmContact?> FindContactByEmailAsync(string email);
    Task<CrmContact?> FindContactByIdAsync(Guid id);
    Task<int?> OptionSetValueAsync(string entity, string attribute, string label);
    Task<Guid> CreateContactAsync(RegisterRequest r, int? languageOption);
    Task<bool> VerificationCodeValidAsync(string code, bool consume);
}
public class DataverseRepository : IDataverseRepository
{
    private readonly DataverseClientFactory _f;
    public DataverseRepository(DataverseClientFactory f) => _f = f;
    private IOrganizationServiceAsync2 Svc => _f.Client;
    private static CrmContact Map(Entity e) => new(e.Id,
        e.GetAttributeValue<string>("emailaddress1"), e.GetAttributeValue<string>("firstname"),
        e.GetAttributeValue<string>("lastname"), e.GetAttributeValue<OptionSetValue>("new_stanowisko")?.Value,
        e.GetAttributeValue<bool?>("new_aireceptionist") ?? false);
    private static readonly string[] Cols = { "emailaddress1","firstname","lastname","new_stanowisko","new_aireceptionist" };
    public async Task<CrmContact?> FindContactByEmailAsync(string email)
    {
        var q = new QueryExpression("contact") { ColumnSet = new ColumnSet(Cols), TopCount = 1 };
        q.Criteria.AddCondition("emailaddress1", ConditionOperator.Equal, email);
        var res = await Svc.RetrieveMultipleAsync(q);
        return res.Entities.Count == 0 ? null : Map(res.Entities[0]);
    }
    public async Task<CrmContact?> FindContactByIdAsync(Guid id)
    {
        try { return Map(await Svc.RetrieveAsync("contact", id, new ColumnSet(Cols))); }
        catch { return null; }
    }
    public async Task<int?> OptionSetValueAsync(string entity, string attribute, string label)
    {
        var resp = (RetrieveAttributeResponse)await Svc.ExecuteAsync(new RetrieveAttributeRequest
            { EntityLogicalName = entity, LogicalName = attribute, RetrieveAsIfPublished = true });
        if (resp.AttributeMetadata is not PicklistAttributeMetadata pick) return null;
        foreach (var o in pick.OptionSet.Options)
            if (string.Equals(o.Label?.UserLocalizedLabel?.Label, label, StringComparison.OrdinalIgnoreCase))
                return o.Value;
        return null;
    }
    private async Task<Guid> GetOrCreateAsync(string entity, string nameAttr, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Guid.Empty;
        var q = new QueryExpression(entity) { ColumnSet = new ColumnSet(nameAttr), TopCount = 1 };
        q.Criteria.AddCondition(nameAttr, ConditionOperator.Equal, name);
        var res = await Svc.RetrieveMultipleAsync(q);
        if (res.Entities.Count > 0) return res.Entities[0].Id;
        return await Svc.CreateAsync(new Entity(entity) { [nameAttr] = name });
    }
    public async Task<Guid> CreateContactAsync(RegisterRequest r, int? languageOption)
    {
        var e = new Entity("contact");
        e["middlename"] = r.Login; e["telephone1"] = r.Phone; e["mobilephone"] = r.Phone;
        e["new_kodweryfikacjisms"] = r.Code; e["firstname"] = r.Name; e["lastname"] = r.Surname;
        e["emailaddress1"] = r.Email; e["new_budynek"] = r.Number;
        if (r.CountryId != Guid.Empty) e["new_kraj"] = new EntityReference("new_panstwo", r.CountryId);
        var city = await GetOrCreateAsync("new_miejscowosc", "new_name", r.City);
        if (city != Guid.Empty) e["new_miejscowosc"] = new EntityReference("new_miejscowosc", city);
        var street = await GetOrCreateAsync("new_adres", "new_name", r.Street);
        if (street != Guid.Empty) e["new_ulica"] = new EntityReference("new_adres", street);
        var postal = await GetOrCreateAsync("new_kodpocztowy", "new_name", r.PostalCode);
        if (postal != Guid.Empty) e["new_kodpocztowy"] = new EntityReference("new_kodpocztowy", postal);
        if (int.TryParse(r.AccountType, out var at)) e["new_stanowisko"] = new OptionSetValue(at);
        if (languageOption.HasValue) e["new_jezyk"] = new OptionSetValue(languageOption.Value);
        if (r.Lat.HasValue) e["new_latgeo"] = r.Lat.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (r.Lng.HasValue) e["new_lnggeo"] = r.Lng.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return await Svc.CreateAsync(e);
    }
    public async Task<bool> VerificationCodeValidAsync(string code, bool consume)
    {
        var q = new QueryExpression("new_kodweryfikacyjny") { ColumnSet = new ColumnSet("new_kodweryfikacyjny","new_datawykorzystania"), TopCount = 1 };
        q.Criteria.AddCondition("new_kodweryfikacyjny", ConditionOperator.Equal, code);
        q.Criteria.AddCondition("new_datawykorzystania", ConditionOperator.Null);
        var res = await Svc.RetrieveMultipleAsync(q);
        if (res.Entities.Count == 0) return false;
        if (consume)
        {
            var upd = new Entity("new_kodweryfikacyjny", res.Entities[0].Id)
                { ["new_datawykorzystania"] = DateTime.UtcNow };
            await Svc.UpdateAsync(upd);
        }
        return true;
    }
}
