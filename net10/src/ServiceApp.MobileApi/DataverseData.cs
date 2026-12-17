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
    // Stage 4B GetUserData aggregate; null when the contact does not exist.
    Task<CrmUserProfile?> GetUserProfileAsync(Guid contactId, string? cultureHeader);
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
    // Legacy AccountRepository.GetUserData, same CRM entities/fields:
    // contact (+entityimage), po_creditcard by po_contactid, account by
    // primarycontactid, new_swiadczona_usuga -> subject (+new_tematy_tlumaczenia
    // for the culture language option), new_lokal apartments, country
    // new_panstwo.new_aireceptionist. Logical names are the early-bound Xrm
    // property names lower-cased, as elsewhere in this file.
    public async Task<CrmUserProfile?> GetUserProfileAsync(Guid contactId, string? cultureHeader)
    {
        Entity contact;
        try
        {
            contact = await Svc.RetrieveAsync("contact", contactId, new ColumnSet(
                "firstname", "lastname", "new_budynek", "new_miejscowosc", "new_kraj",
                "new_kodpocztowy", "new_ulica", "emailaddress1", "mobilephone",
                "new_stanowisko", "new_latgeo", "new_lnggeo", "new_orderacceptingfee",
                "new_convertbalance", "entityimage"));
        }
        catch { return null; } // legacy: contact null -> 500
        async Task<CrmLookup?> Lookup(string attr)
        {
            var r = contact.GetAttributeValue<EntityReference>(attr);
            if (r == null) return null;
            var name = r.Name;
            if (string.IsNullOrEmpty(name))
            {
                try
                {
                    var target = await Svc.RetrieveAsync(r.LogicalName, r.Id, new ColumnSet("new_name"));
                    name = target.GetAttributeValue<string>("new_name");
                }
                catch { /* keep null name, legacy EntityReference.Name */ }
            }
            return new CrmLookup(r.Id, name);
        }
        var country = await Lookup("new_kraj");
        var aiReceptionist = false;
        if (country != null)
        {
            try
            {
                var c = await Svc.RetrieveAsync("new_panstwo", country.Id, new ColumnSet("new_aireceptionist"));
                aiReceptionist = c.GetAttributeValue<bool?>("new_aireceptionist") == true;
            }
            catch { aiReceptionist = false; } // legacy catch: field may not exist yet
        }
        // contact.priceList (early-bound) -> pricelevel. Its logical name is
        // not in the repo (generated Xrm context), so probe candidates in
        // isolation: a wrong column must not fail the whole profile.
        string? priceListName = null;
        foreach (var attr in new[] { "pricelist", "new_pricelist" })
        {
            try
            {
                var e = await Svc.RetrieveAsync("contact", contactId, new ColumnSet(attr));
                var r = e.GetAttributeValue<EntityReference>(attr);
                if (r != null) { priceListName = r.Name; break; }
            }
            catch { /* try next candidate */ }
        }
        CrmCreditCard? card = null;
        var cardQuery = new QueryExpression("po_creditcard")
        {
            ColumnSet = new ColumnSet("po_number", "po_expmonth", "po_expyear", "po_type"),
            TopCount = 1,
        };
        cardQuery.Criteria.AddCondition("po_contactid", ConditionOperator.Equal, contactId);
        var cards = await Svc.RetrieveMultipleAsync(cardQuery);
        if (cards.Entities.Count > 0)
        {
            var e = cards.Entities[0];
            var type = e.GetAttributeValue<OptionSetValue>("po_type")?.Value ?? 0;
            card = new CrmCreditCard(e.GetAttributeValue<string>("po_number"),
                e.GetAttributeValue<int?>("po_expmonth") ?? 0,
                e.GetAttributeValue<int?>("po_expyear") ?? 0, type,
                await OptionSetLabelAsync("po_creditcard", "po_type", type));
        }
        var accountQuery = new QueryExpression("account")
        {
            ColumnSet = new ColumnSet("name", "new_nip", "description", "new_obszardzialalnosci"),
        };
        accountQuery.Criteria.AddCondition("primarycontactid", ConditionOperator.Equal, contactId);
        var accounts = (await Svc.RetrieveMultipleAsync(accountQuery)).Entities;
        var account = accounts.Count > 0 ? accounts[0] : null;
        var services = new List<CrmProvidedService>();
        if (accounts.Count > 0)
        {
            // Legacy joins services across every account of the contact, but
            // only exposes them when a (first) account exists.
            var svcQuery = new QueryExpression("new_swiadczona_usuga")
            { ColumnSet = new ColumnSet("new_swiadczona_usluga") };
            svcQuery.Criteria.AddCondition("new_klient", ConditionOperator.In,
                accounts.Select(a => (object)a.Id).ToArray());
            var subjectIds = (await Svc.RetrieveMultipleAsync(svcQuery)).Entities
                .Select(e => e.GetAttributeValue<EntityReference>("new_swiadczona_usluga")?.Id)
                .Where(id => id.HasValue).Select(id => id!.Value).ToList();
            if (subjectIds.Count > 0)
            {
                var subjectQuery = new QueryExpression("subject") { ColumnSet = new ColumnSet("title") };
                subjectQuery.Criteria.AddCondition("subjectid", ConditionOperator.In,
                    subjectIds.Distinct().Select(id => (object)id).ToArray());
                var titles = (await Svc.RetrieveMultipleAsync(subjectQuery)).Entities
                    .ToDictionary(e => e.Id, e => e.GetAttributeValue<string>("title"));
                var language = LegacyCulture.LanguageOption(LegacyCulture.FromHeader(cultureHeader));
                var trQuery = new QueryExpression("new_tematy_tlumaczenia")
                { ColumnSet = new ColumnSet("new_temat", "new_tlumaczenie") };
                trQuery.Criteria.AddCondition("new_jezyk", ConditionOperator.Equal, language);
                trQuery.Criteria.AddCondition("new_temat", ConditionOperator.In,
                    subjectIds.Distinct().Select(id => (object)id).ToArray());
                var translations = new Dictionary<Guid, string?>();
                foreach (var t in (await Svc.RetrieveMultipleAsync(trQuery)).Entities)
                {
                    var topic = t.GetAttributeValue<EntityReference>("new_temat")?.Id;
                    if (topic.HasValue && !translations.ContainsKey(topic.Value))
                        translations[topic.Value] = t.GetAttributeValue<string>("new_tlumaczenie");
                }
                services = subjectIds.Select(id => new CrmProvidedService(id,
                    translations.TryGetValue(id, out var tr) && tr != null
                        ? tr : titles.GetValueOrDefault(id))).ToList();
            }
        }
        var aptQuery = new QueryExpression("new_lokal")
        { ColumnSet = new ColumnSet("new_name", "new_najemca1") };
        var or = new FilterExpression(LogicalOperator.Or);
        foreach (var attr in new[] { "new_najemca1", "new_wasciciel", "new_wlasciciel2", "new_wlasciciel3" })
            or.AddCondition(attr, ConditionOperator.Equal, contactId);
        aptQuery.Criteria.AddFilter(or);
        aptQuery.Orders.Add(new OrderExpression("new_name", OrderType.Ascending));
        var apartments = (await Svc.RetrieveMultipleAsync(aptQuery)).Entities
            .Select(e => new CrmApartment(e.Id, e.GetAttributeValue<string>("new_name"),
                e.GetAttributeValue<EntityReference>("new_najemca1")?.Id == contactId)).ToList();
        return new CrmUserProfile(
            contactId,
            contact.GetAttributeValue<string>("firstname"),
            contact.GetAttributeValue<string>("lastname"),
            contact.GetAttributeValue<string>("new_budynek"),
            await Lookup("new_miejscowosc"), country,
            await Lookup("new_kodpocztowy"), await Lookup("new_ulica"),
            contact.GetAttributeValue<string>("emailaddress1"),
            contact.GetAttributeValue<string>("mobilephone"),
            contact.GetAttributeValue<OptionSetValue>("new_stanowisko")?.Value,
            contact.GetAttributeValue<string>("new_latgeo"),
            contact.GetAttributeValue<string>("new_lnggeo"),
            contact.GetAttributeValue<bool?>("new_orderacceptingfee") ?? false,
            priceListName,
            contact.GetAttributeValue<bool?>("new_convertbalance") ?? false,
            contact.GetAttributeValue<byte[]>("entityimage"),
            aiReceptionist, card,
            account?.GetAttributeValue<string>("name"),
            account?.GetAttributeValue<string>("new_nip"),
            account?.GetAttributeValue<string>("description"),
            account?.GetAttributeValue<OptionSetValue>("new_obszardzialalnosci")?.Value,
            account != null, services, apartments);
    }
    // Legacy controller: RetrieveOptionSet(...).Options
    //   .Where(Value == type).Select(Label.LocalizedLabels[0].Label).FirstOrDefault()
    private async Task<string?> OptionSetLabelAsync(string entity, string attribute, int value)
    {
        try
        {
            var resp = (RetrieveAttributeResponse)await Svc.ExecuteAsync(new RetrieveAttributeRequest
                { EntityLogicalName = entity, LogicalName = attribute, RetrieveAsIfPublished = true });
            if (resp.AttributeMetadata is not PicklistAttributeMetadata pick) return null;
            foreach (var o in pick.OptionSet.Options)
                if (o.Value == value)
                    return o.Label?.LocalizedLabels is { Count: > 0 } labels ? labels[0].Label : null;
            return null;
        }
        catch { return null; }
    }
}
