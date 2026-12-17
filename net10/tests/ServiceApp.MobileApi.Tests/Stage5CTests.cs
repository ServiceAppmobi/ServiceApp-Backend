using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using ServiceApp.MobileApi;
using Xunit;
namespace ServiceApp.MobileApi.Tests;
// Stage 5C contract tests: Community/Finance/Payment/Checkout/RealEstate.
public class Stage5CCommunityFinanceTests
{
    [Fact] public void RegisterFailureValidationKeepsLegacyCodes() {
        var ok = new RegisterFailureRequest(Guid.NewGuid(), "Leak", "Water", null);
        Assert.Null(ok.Validate());
        Assert.Equal("299", (ok with { Title = "" }).Validate());
        Assert.Equal("300", (ok with { Description = null }).Validate());
        Assert.Equal("301", (ok with { SubjectId = Guid.Empty }).Validate());
    }
    [Fact] public void LegacyMapValuesVerbatim() {
        Assert.Equal(14, LegacyMap.RentPaymentDays(100000004));
        Assert.Equal(30, LegacyMap.RentPaymentDays(100000007));
        Assert.Equal(0, LegacyMap.RentPaymentDays(7));
        Assert.Equal("Wolne", LegacyMap.LocalStatus(100000000));
        Assert.Equal("Wynajete", LegacyMap.LocalStatus(100000002));
        Assert.Equal("Wykupione", LegacyMap.LegalStatus(100000001));
        Assert.Equal("Przelew bankowy", LegacyMap.PaymentType(100000001));
        Assert.Equal("Faktura", LegacyMap.AccountTypeName(100000000));
        Assert.Equal("Niezapłacone", LegacyMap.StatusPay(100000001));
        Assert.Equal("", LegacyMap.PaymentType(42));
    }
    [Fact] public void RentBalanceMoneyFormat() {
        Assert.Equal("1,234.50 PLN", LegacyMap.Money(1234.5m, "PLN", "en-US"));
        Assert.Equal("0.00 ", LegacyMap.Money(null, null, "en-US"));
    }
    [Fact] public void EnvelopeShapesMatchLegacy() {
        var ok = CommunityFinanceEndpoints.Envelope(new JsonArray(), "");
        Assert.Equal("OK", ok["status"]!.GetValue<string>());
        Assert.Equal("", ok["messages"]!.GetValue<string>());
        var err = CommunityFinanceEndpoints.ErrorEnvelope("054");
        Assert.Equal("ERROR", err["status"]!.GetValue<string>());
        Assert.Equal("054", err["code"]!.GetValue<string>());
        Assert.Equal("", err["data"]!.GetValue<string>());
    }
    [Fact] public void ListParameterParsesLegacyBody() {
        var id = Guid.NewGuid();
        using var doc = JsonDocument.Parse(
            $"{{\"selectedCommunityId\":\"{id}\",\"switchAdmin\":true,\"page\":2}}");
        var p = ListParameter.Parse(doc.RootElement);
        Assert.Equal(id, p.SelectedCommunityId);
        Assert.True(p.SwitchAdmin);
        Assert.Equal(2, p.Page);
        Assert.Equal(Guid.Empty, ListParameter.Parse(null).SelectedCommunityId);
    }
    [Fact] public async Task InMemoryRepositoryServesCommunityFinance() {
        var repo = new InMemoryCommunityFinanceRepository { Member = true, Balance = 42m };
        Assert.True(await repo.IsCommunityMemberAsync(Guid.NewGuid()));
        Assert.Equal(42m, await repo.RentBalanceAsync(Guid.NewGuid()));
        Assert.Null(await repo.AddAdvanceAsync(Guid.NewGuid().ToString(), 10m, "note"));
        Assert.Equal("552", await repo.AddAdvanceAsync("nope", 10m, "note"));
    }
}

public class Stage5CPaymentTests
{
    [Fact] public void ValidationMessagesVerbatim() {
        Assert.Equal("OrderId is required.", PaymentLogic.BeginPaymentError(Guid.Empty));
        Assert.Null(PaymentLogic.BeginPaymentError(Guid.NewGuid()));
        Assert.Equal("ServiceId is required.",
            PaymentLogic.PromotionError(Guid.Empty, "x", 1, null));
        Assert.Equal("Description is required.",
            PaymentLogic.PromotionError(Guid.NewGuid(), " ", 1, null));
        Assert.Equal("Description is too long.",
            PaymentLogic.PromotionError(Guid.NewGuid(), new string('x', 1001), 1, null));
        Assert.Equal("RadiusKilometers must be greater than zero.",
            PaymentLogic.PromotionError(Guid.NewGuid(), "x", 0, null));
        Assert.Equal("MaxRecipients must be greater than zero.",
            PaymentLogic.PromotionError(Guid.NewGuid(), "x", 1, 0));
        Assert.Null(PaymentLogic.PromotionError(Guid.NewGuid(), "x", 1, 5));
    }
    [Fact] public void AcceptanceProductSelectionMatchesLegacy() {
        Assert.Equal("prod_ScqCtPDg6FFrTI", PaymentLogic.AcceptanceProductId("Brasil"));
        Assert.Equal("prod_ScqE5gJfA4jF8T", PaymentLogic.AcceptanceProductId("México"));
        Assert.Null(PaymentLogic.AcceptanceProductId("Poland"));
        var products = new List<StripeProductRow> {
            new("p1", true, "Acceptance of an Service Request", "Poland"),
            new("p2", false, "Acceptance of an Service Request", "Poland"),
            new("p3", true, "Service Promotion", "Poland") };
        Assert.Equal("p1", PaymentLogic.FindProduct(products,
            "Acceptance of an Service Request", "poland")!.Id);
        Assert.Equal("p3", PaymentLogic.FindProduct(products,
            "Service Promotion", "Poland")!.Id);
        var prices = new List<StripePriceRow> {
            new("pr1", false, "pln", 500m, "p1"), new("pr2", true, "pln", 700m, "p1") };
        Assert.Equal("pr2", PaymentLogic.FindPrice(prices, "p1")!.Id);
    }
    [Fact] public void PriceInfoAmountZeroDecimalRule() {
        Assert.Equal(7m, PaymentLogic.PriceInfoAmount(
            new StripePriceRow("pr", true, "pln", 700m, "p")));
        Assert.Equal(700m, PaymentLogic.PriceInfoAmount(
            new StripePriceRow("pr", true, "jpy", 700m, "p")));
        Assert.NotNull(PaymentLogic.CurrencySymbol("PLN"));
    }
    [Fact] public void PaymentIntentResponseShape() {
        var r = PaymentLogic.PaymentIntentResponse("cs", "ek", "cus", 700m, "PLN", "p", "pr");
        Assert.Equal("cs", r["clientSecret"]!.GetValue<string>());
        Assert.Equal("ek", r["ephemeralKey"]!.GetValue<string>());
        Assert.Equal("cus", r["customerId"]!.GetValue<string>());
        Assert.Equal(700m, r["amount"]!.GetValue<decimal>());
    }
    private sealed class FakeHandler : HttpMessageHandler
    {
        public List<(string Method, string Url, string Body, string? Auth)> Calls { get; } = new();
        private readonly Func<HttpRequestMessage, string, (HttpStatusCode, string)> _respond;
        public FakeHandler(Func<HttpRequestMessage, string, (HttpStatusCode, string)> respond) =>
            _respond = respond;
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync();
            Calls.Add((request.Method.Method, request.RequestUri!.ToString(), body,
                request.Headers.Authorization?.ToString()));
            var (status, text) = _respond(request, body);
            return new HttpResponseMessage(status)
                { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }
    private static LegacyConfig Config() => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> {
            { "Api-Key", "test-key" }, { "Stripe_Account", "sk_test_dummy" } }).Build());
    [Fact] public async Task StripeClientListsProductsAndCreatesIntent() {
        var handler = new FakeHandler((req, _) => req.RequestUri!.AbsolutePath switch
        {
            "/v1/products" => (HttpStatusCode.OK,
                "{\"data\":[{\"id\":\"p1\",\"active\":true,\"description\":\"Service Promotion\",\"unit_label\":\"Brazil\"}],\"has_more\":false}"),
            "/v1/prices" => (HttpStatusCode.OK,
                "{\"data\":[{\"id\":\"pr1\",\"active\":true,\"currency\":\"brl\",\"unit_amount_decimal\":\"1500\",\"product\":{\"id\":\"p1\"}}],\"has_more\":false}"),
            _ => (HttpStatusCode.OK, "{\"id\":\"pi_1\",\"client_secret\":\"cs_1\"}"),
        });
        var client = new PaymentStripeClient(new HttpClient(handler), Config(), "https://stripe.test");
        var product = await client.PromotionProductAsync("Brazil");
        Assert.Equal("p1", product!.Id);
        var price = await client.PriceForProductAsync("p1");
        Assert.Equal(1500m, price!.UnitAmountDecimal);
        var intent = await client.CreatePaymentIntentAsync(new List<KeyValuePair<string, string>> {
            new("customer", "cus_1"), new("amount", "1500"), new("currency", "BRL"),
            new("metadata[purpose]", "service_promotion") });
        Assert.Equal("cs_1", intent.GetProperty("client_secret").GetString());
        Assert.Contains("metadata%5Bpurpose%5D=service_promotion", handler.Calls[^1].Body);
        Assert.Equal("Bearer sk_test_dummy", handler.Calls[^1].Auth);
    }
    [Fact] public async Task StripeClientSurfacesStripeErrorMessage() {
        var handler = new FakeHandler((_, _) => (HttpStatusCode.BadRequest,
            "{\"error\":{\"message\":\"No such customer\"}}"));
        var client = new PaymentStripeClient(new HttpClient(handler), Config(), "https://stripe.test");
        var ex = await Assert.ThrowsAsync<StripeApiException>(
            () => client.ListPaymentMethodsAsync("cus_x"));
        Assert.Equal("No such customer", ex.Message);
    }
}

public class Stage5CCheckoutTests
{
    [Fact] public void BraintreeXmlBuildAndParse() {
        Assert.Equal("<client-token></client-token>", BraintreeClient.ClientTokenXml(null));
        Assert.Contains("<customer-id>c1</customer-id>", BraintreeClient.ClientTokenXml("c1"));
        Assert.Equal("tok123", BraintreeClient.ParseClientToken(
            "<client-token><value>tok123</value></client-token>"));
        var sale = BraintreeClient.SaleXml(12.5m, "nonce&1");
        Assert.Contains("<amount>12.50</amount>", sale);
        Assert.Contains("nonce&amp;1", sale);
        Assert.Contains("<submit-for-settlement>true</submit-for-settlement>", sale);
        var ok = BraintreeClient.ParseSale(
            "<transaction><id>tx1</id><status>submitted_for_settlement</status></transaction>");
        Assert.Equal("tx1", ok.TransactionId);
        Assert.Equal("SubmittedForSettlement", ok.Status);
        var bad = BraintreeClient.ParseSale(
            "<api-error-response><errors><errors type=\"array\"><error><code>91565</code>" +
            "<message>Invalid nonce</message></error></errors></errors></api-error-response>");
        Assert.Null(bad.TransactionId);
        Assert.Equal(("91565", "Invalid nonce"), bad.Errors[0]);
    }
    [Fact] public void BraintreeTransactionSearchParse() {
        var rows = BraintreeClient.ParseTransactions(
            "<transactions type=\"array\"><transaction><id>tx1</id><status>settled</status>" +
            "<amount>10.00</amount><currency-iso-code>EUR</currency-iso-code>" +
            "<created-at>2026-12-17T10:00:00Z</created-at>" +
            "<customer><id>c1</id></customer></transaction></transactions>");
        Assert.Single(rows);
        Assert.Equal("Settled", rows[0]!["status"]!.GetValue<string>());
        Assert.Equal(10m, rows[0]!["amount"]!.GetValue<decimal>());
    }
    [Fact] public void ExchangeRateParse() {
        Assert.Equal(0.92, PaymentCheckoutEndpoints.ParseExchangeRateEur(
            "{\"base\":\"USD\",\"rates\":{\"EUR\":0.92}}"));
        Assert.Null(PaymentCheckoutEndpoints.ParseExchangeRateEur(
            "{\"error\":true,\"message\":\"bad\"}"));
        Assert.Null(PaymentCheckoutEndpoints.ParseExchangeRateEur("not json"));
    }
    [Fact] public async Task BraintreeClientUsesLegacyConfigNamesAndBasicAuth() {
        string? auth = null; string? url = null;
        var handler = new Handler(req => {
            auth = req.Headers.Authorization?.ToString();
            url = req.RequestUri!.ToString();
            return "<client-token><value>tok</value></client-token>";
        });
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> {
                { "BraintreeEnvironment", "sandbox" }, { "BraintreeMerchantId", "m1" },
                { "BraintreePublicKey", "pub" }, { "BraintreePrivateKey", "priv" } }).Build();
        var client = new BraintreeClient(new HttpClient(handler), config);
        Assert.True(client.IsConfigured);
        Assert.Equal("tok", await client.GenerateClientTokenAsync(null));
        Assert.Equal("https://api.sandbox.braintreegateway.com/merchants/m1/client_token", url);
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("pub:priv")), auth);
    }
    private sealed class Handler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string> _respond;
        public Handler(Func<HttpRequestMessage, string> respond) => _respond = respond;
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent(_respond(request), Encoding.UTF8, "application/xml") });
    }
}
