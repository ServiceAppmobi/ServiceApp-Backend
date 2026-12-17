using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using ServiceApp.MobileApi;
using Xunit;
namespace ServiceApp.MobileApi.Tests;

// Stage 5A: push sending, Google Places + InsertContact, billing
// pix/verify/cancel. Legacy routes/JSON/config key names; no live calls.
public class FakeHttpHandler : HttpMessageHandler
{
    public List<(string Method, string Url, string Body, string? Authorization)> Requests = new();
    private readonly Func<HttpRequestMessage, string, HttpResponseMessage> _respond;
    public FakeHttpHandler(Func<HttpRequestMessage, string, HttpResponseMessage> respond) =>
        _respond = respond;
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content == null ? ""
            : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method.Method, request.RequestUri!.ToString(), body,
            request.Headers.Authorization?.ToString()
            ?? (request.Headers.TryGetValues("Authorization", out var values)
                ? values.FirstOrDefault() : null)));
        return _respond(request, body);
    }
    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

public class Stage5PushTests
{
    private static LegacyConfig Cfg(Dictionary<string, string?> values) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
    private static PushDevice Android(string handle = "fcm-token") =>
        new("dev-android", handle, PushDevice.PlatformAndroid, true);
    private static PushDevice Ios(string handle = "apns-token") =>
        new("dev-ios", handle, PushDevice.PlatformIos, true);

    [Fact] public void PushConfigUsesExactLegacyKeyNames()
    {
        var cfg = Cfg(new()
        {
            ["googleSenderAuthToken"] = "server-key",
            ["googleSenderId"] = "12345",
            ["apnsEnviroment"] = "sandbox", // legacy spelling
            ["apnsCertyficateFilePath"] = "/content/push-cert-Prop2022.p12",
            ["apnsCertyficatePassword"] = "cert-pass",
            ["firebaseAppFilePath"] = "/content/service-firebase.json",
            ["GoogleAPIkey"] = "google-key",
        });
        Assert.Equal("server-key", cfg.GoogleSenderAuthToken);
        Assert.Equal("12345", cfg.GoogleSenderId);
        Assert.Equal("sandbox", cfg.ApnsEnvironment);
        Assert.Equal("/content/push-cert-Prop2022.p12", cfg.ApnsCertificateFilePath);
        Assert.Equal("cert-pass", cfg.ApnsCertificatePassword);
        Assert.Equal("/content/service-firebase.json", cfg.FirebaseAppFilePath);
        Assert.Equal("google-key", cfg.GoogleApiKey);
        Assert.Equal("com.izarzadca.bepro", cfg.ApnsTopic);
    }

    [Fact] public async Task AndroidLegacyServerKeySendAndPerDeviceError()
    {
        var handler = new FakeHttpHandler((req, body) => FakeHttpHandler.Json(
            body.Contains("bad-token")
                ? "{\"results\":[{\"error\":\"NotRegistered\"}]}"
                : "{\"results\":[{\"message_id\":\"1\"}]}"));
        var sender = new PushNotificationSender(new HttpClient(handler),
            Cfg(new() { ["googleSenderAuthToken"] = "server-key" }));
        var result = await sender.SendPushAsync(
            new[] { Android(), Android("bad-token") },
            "There is a new service request!",
            PushActionType.ProviderServicePending, "order-1");
        Assert.Equal(1, result.Sent);
        Assert.Equal(1, result.Failed);
        Assert.Null(result.Results[0].Error);
        Assert.Equal("fcm_NotRegistered", result.Results[1].Error);
        Assert.All(handler.Requests, r =>
        {
            Assert.Equal("https://fcm.googleapis.com/fcm/send", r.Url);
            Assert.Equal("key=server-key", r.Authorization);
        });
        using var payload = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.Equal("fcm-token", payload.RootElement.GetProperty("to").GetString());
        var data = payload.RootElement.GetProperty("data");
        Assert.Equal("ProviderServicePending", data.GetProperty("action").GetString());
        Assert.Equal("order-1", data.GetProperty("id").GetString());
        // Result JSON keeps the legacy sendPushResult slot shape, no handles.
        var json = result.ToJson().ToJsonString();
        Assert.Contains("\"sent\":1", json);
        Assert.DoesNotContain("fcm-token", json);
    }

    [Fact] public async Task AndroidFcmV1UsesServiceAccountFile()
    {
        using var rsa = RSA.Create(2048);
        var serviceAccount = JsonSerializer.Serialize(new
        {
            project_id = "serviceapp-test",
            client_email = "push@serviceapp-test.iam.gserviceaccount.com",
            private_key = rsa.ExportPkcs8PrivateKeyPem(),
        });
        var handler = new FakeHttpHandler((req, body) =>
            req.RequestUri!.Host == "oauth2.googleapis.com"
                ? FakeHttpHandler.Json("{\"access_token\":\"ya29.test\",\"expires_in\":3600}")
                : FakeHttpHandler.Json("{\"name\":\"projects/serviceapp-test/messages/1\"}"));
        var sender = new PushNotificationSender(new HttpClient(handler),
            Cfg(new() { ["firebaseAppFilePath"] = "/content/service-firebase.json" }),
            _ => serviceAccount, null);
        var result = await sender.SendPushAsync(new[] { Android() },
            "Great Service!", PushActionType.ProviderServiceRating, "order-2");
        Assert.Equal(1, result.Sent);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("assertion=", handler.Requests[0].Body);
        var send = handler.Requests[1];
        Assert.Equal(
            "https://fcm.googleapis.com/v1/projects/serviceapp-test/messages:send",
            send.Url);
        Assert.Equal("Bearer ya29.test", send.Authorization);
        using var payload = JsonDocument.Parse(send.Body);
        var message = payload.RootElement.GetProperty("message");
        Assert.Equal("fcm-token", message.GetProperty("token").GetString());
        Assert.Equal("Great Service!",
            message.GetProperty("notification").GetProperty("body").GetString());
        Assert.Equal("ProviderServiceRating",
            message.GetProperty("data").GetProperty("action").GetString());
    }

    [Fact] public async Task UnconfiguredAndInactiveDevicesFailSoft()
    {
        var handler = new FakeHttpHandler((req, body) => FakeHttpHandler.Json("{}"));
        var sender = new PushNotificationSender(new HttpClient(handler), Cfg(new()));
        var result = await sender.SendPushAsync(new[]
        {
            Android(), Ios(),
            new PushDevice("dev-off", "handle", PushDevice.PlatformAndroid, false),
            new PushDevice("dev-win", "handle", PushDevice.PlatformWindows, true),
        }, "hello");
        Assert.Equal(0, result.Sent);
        Assert.Equal(4, result.Failed);
        Assert.Equal("push_not_configured", result.Results[0].Error);
        Assert.Equal("push_not_configured", result.Results[1].Error);
        Assert.Equal("inactive_device", result.Results[2].Error);
        Assert.Equal("unsupported_platform", result.Results[3].Error);
        Assert.Empty(handler.Requests); // nothing sent without credentials
    }
}

public class Stage5PlacesTests
{
    private static LegacyConfig Cfg() => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
            { ["GoogleAPIkey"] = "google-key" }).Build());

    [Fact] public async Task PlacesNearbyDetailsPagingAndDedupe()
    {
        var handler = new FakeHttpHandler((req, body) =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("nearbysearch") && !url.Contains("pagetoken=page2"))
                return FakeHttpHandler.Json(
                    "{\"results\":[{\"place_id\":\"p1\"},{\"place_id\":\"p2\"}],"
                    + "\"next_page_token\":\"page2\"}");
            if (url.Contains("nearbysearch"))
                return FakeHttpHandler.Json(
                    "{\"results\":[{\"place_id\":\"p3\"},{\"place_id\":\"p4\"}]}");
            if (url.Contains("placeid=p1") || url.Contains("placeid=p3"))
                return FakeHttpHandler.Json("{\"result\":{\"name\":\"Plumber One\","
                    + "\"international_phone_number\":\"+55 11 99999-0001\","
                    + "\"geometry\":{\"location\":{\"lat\":-23.55,\"lng\":-46.63}},"
                    + "\"address_components\":["
                    + "{\"long_name\":\"Rua A\",\"types\":[\"route\"]},"
                    + "{\"long_name\":\"10\",\"types\":[\"street_number\"]},"
                    + "{\"long_name\":\"01310-100\",\"types\":[\"postal_code\"]},"
                    + "{\"long_name\":\"Sao Paulo\",\"types\":[\"locality\"]}]}}");
            if (url.Contains("placeid=p2"))
                return FakeHttpHandler.Json(
                    "{\"result\":{\"name\":\"No Phone\",\"geometry\":"
                    + "{\"location\":{\"lat\":1,\"lng\":2}}}}");
            return FakeHttpHandler.Json("{\"result\":{\"name\":\"Electric Two\","
                + "\"formatted_phone_number\":\"+55 11 99999-0002\","
                + "\"geometry\":{\"location\":{\"lat\":-23.56,\"lng\":-46.64}}}}");
        });
        var google = new MarketplaceGoogle(new HttpClient(handler), Cfg());
        var contacts = await google.PlacesAsync("Plumber", -23.5505, -46.6333);
        // p2 skipped (no phone), p3 duplicate phone of p1, p4 kept.
        Assert.Equal(2, contacts.Count);
        Assert.Equal("Plumber One", contacts[0].Name);
        Assert.Equal("+55 11 99999-0001", contacts[0].Phone);
        Assert.Equal("Rua A 10", contacts[0].Street);
        Assert.Equal("01310-100", contacts[0].PostalCode);
        Assert.Equal("Sao Paulo", contacts[0].City);
        Assert.Equal("-23.55", contacts[0].Lat);
        Assert.Equal("Electric Two", contacts[1].Name);
        var nearby = handler.Requests.Where(r => r.Url.Contains("nearbysearch")).ToList();
        Assert.Equal(2, nearby.Count);
        Assert.All(nearby, r =>
        {
            Assert.Contains("radius=5000", r.Url);
            Assert.Contains("types=plumber", r.Url); // legacy lower-cased type
            Assert.Contains("location=-23.5505,-46.6333", r.Url);
        });
        Assert.Contains("pagetoken=page2", nearby[1].Url);
    }

    [Fact] public async Task PlacesWithoutKeyOrOnFailureIsEmpty()
    {
        var noKey = new MarketplaceGoogle(new HttpClient(new FakeHttpHandler(
            (req, body) => FakeHttpHandler.Json("{}"))),
            new LegacyConfig(new ConfigurationBuilder().Build()));
        Assert.Empty(await noKey.PlacesAsync("Plumber", 0, 0));
        var failing = new MarketplaceGoogle(new HttpClient(new FakeHttpHandler(
            (req, body) => FakeHttpHandler.Json("{}", HttpStatusCode.Forbidden))), Cfg());
        Assert.Empty(await failing.PlacesAsync("Plumber", 0, 0));
    }

    [Fact] public async Task InsertContactsDedupesByPhone()
    {
        var repo = new InMemoryMarketplaceRepository();
        var contact = new PlaceContact("Plumber One", "+55 11 99999-0001",
            "Rua A 10", "01310-100", "Sao Paulo", "-23.55", "-46.63");
        Assert.Equal(1, await repo.InsertContactsAsync(
            new() { contact, contact }, Guid.NewGuid()));
        Assert.Equal(0, await repo.InsertContactsAsync(
            new() { contact }, Guid.NewGuid()));
        Assert.Single(repo.InsertedContacts);
    }
}

public class Stage5BillingTests
{
    private static (BillingService Svc, InMemoryTenantRepository Tenants, FakeStripe Stripe)
        Setup()
    {
        var tenants = new InMemoryTenantRepository();
        var stripe = new FakeStripe();
        var cfg = new LegacyConfig(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Api-Key"] = "app-key",
                ["Stripe_Account"] = "sk_test_fake",
            }).Build());
        return (new BillingService(new PlanCatalog(), tenants, stripe, cfg),
            tenants, stripe);
    }
    private static TenantAuthContext Bearer(string userName) =>
        new(new[] { userName, "guid-1" }, null, true, false);
    private static JsonElement Json(object? body) => JsonSerializer.SerializeToElement(body);
    private static async Task<ReceptionistTenantInfoDto> Provision(BillingService svc)
    {
        var r = await svc.ProvisionAsync(new ReceptionistProvisionRequest(
            null, null, "Biz", "Owner", "+5511999", "pt", "BR"), Bearer("pawel"));
        Assert.Equal(200, r.Status);
        return (ReceptionistTenantInfoDto)r.Body!;
    }

    [Fact] public async Task PixCreatesLegacyShapedCharge()
    {
        var (svc, _, stripe) = Setup();
        var info = await Provision(svc);
        var r = await svc.CreatePixAsync(info.Id!,
            new ReceptionistPixRequest("starter", "Ana Silva", "ana@example.com",
                "123.456.789-00"), Bearer("pawel"));
        Assert.Equal(200, r.Status);
        var json = Json(r.Body);
        Assert.StartsWith("pi_", json.GetProperty("paymentIntentId").GetString());
        Assert.Equal("requires_action", json.GetProperty("status").GetString());
        Assert.StartsWith("pix-code-", json.GetProperty("pixCode").GetString());
        Assert.Equal("https://example.test/qr.png",
            json.GetProperty("qrImageUrl").GetString());
        Assert.Equal(1893456000, json.GetProperty("expiresAt").GetInt64());
        Assert.Equal(9700, stripe.LastPix!.Value.Amount); // BR starter R$97
        Assert.Equal("Ana Silva", stripe.LastPix.Value.PayerName);
        Assert.Equal("ana@example.com", stripe.LastPix.Value.PayerEmail);
        var metadata = stripe.LastPix.Value.Metadata;
        Assert.Equal(info.Id, metadata["tenant_id"]);
        Assert.Equal("starter", metadata["plan_id"]);
        Assert.Equal("123.456.789-00", metadata["tax_id"]);
        Assert.Equal("BR", metadata["country"]);
        // Default payer name and empty tax id, as legacy.
        await svc.CreatePixAsync(info.Id!,
            new ReceptionistPixRequest("pro", null, null, null), Bearer("pawel"));
        Assert.Equal("ServiceApp User", stripe.LastPix!.Value.PayerName);
        Assert.Equal("", stripe.LastPix.Value.Metadata["tax_id"]);
        Assert.Equal(19700, stripe.LastPix.Value.Amount);
    }

    [Fact] public async Task PixRejectsInvalidPlanAndUnauthorized()
    {
        var (svc, _, stripe) = Setup();
        var info = await Provision(svc);
        var invalid = await svc.CreatePixAsync(info.Id!,
            new ReceptionistPixRequest("nope", null, null, null), Bearer("pawel"));
        Assert.Equal(400, invalid.Status);
        Assert.Equal("Invalid plan.", Json(invalid.Body).GetProperty("message").GetString());
        var unauthorized = await svc.CreatePixAsync(info.Id!,
            new ReceptionistPixRequest("starter", null, null, null), Bearer("mallory"));
        Assert.Equal(401, unauthorized.Status);
        Assert.Equal("tenant_unauthorized",
            Json(unauthorized.Body).GetProperty("error").GetString());
        Assert.Equal(0, stripe.PixCreated);
    }

    [Fact] public async Task VerifyPixActivatesOnceAndIsIdempotent()
    {
        var (svc, tenants, stripe) = Setup();
        var info = await Provision(svc);
        var pix = await svc.CreatePixAsync(info.Id!,
            new ReceptionistPixRequest("starter", "Ana", "ana@example.com", null),
            Bearer("pawel"));
        var piId = Json(pix.Body).GetProperty("paymentIntentId").GetString()!;
        // Not paid yet: legacy returns the PI status and current plan.
        var pending = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest(piId, null, "starter", "BR"),
            Bearer("pawel"));
        Assert.Equal("requires_action", Json(pending.Body).GetProperty("status").GetString());
        Assert.Equal("free", Json(pending.Body).GetProperty("plan").GetString());

        stripe.PaymentIntents[piId] = stripe.PaymentIntents[piId]
            with { Status = "succeeded" };
        var verified = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest(piId, null, "starter", "BR"),
            Bearer("pawel"));
        Assert.Equal(200, verified.Status);
        Assert.Equal("active", Json(verified.Body).GetProperty("status").GetString());
        Assert.Equal("starter", Json(verified.Body).GetProperty("plan").GetString());
        var tenant = tenants.GetTenant(info.Id!)!;
        Assert.Equal("starter", tenant.PlanId);
        Assert.Equal(100, tenant.MinutesLimit);
        Assert.Equal(piId, tenant.StripeSubscriptionId);
        Assert.True(tenant.PaidUntilUtc > DateTime.UtcNow.AddDays(27));
        var paidUntil = tenant.PaidUntilUtc;

        tenant.MinutesUsed = 10;
        tenants.SaveTenant(tenant);
        var again = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest(piId, null, "starter", "BR"),
            Bearer("pawel"));
        Assert.Equal("active", Json(again.Body).GetProperty("status").GetString());
        tenant = tenants.GetTenant(info.Id!)!;
        Assert.Equal(paidUntil, tenant.PaidUntilUtc); // not extended twice
        Assert.Equal(10, tenant.MinutesUsed); // minutes not reset twice
    }

    [Fact] public async Task VerifyRejectsMismatchedPaymentAndBadRequests()
    {
        var (svc, tenants, stripe) = Setup();
        var info = await Provision(svc);
        var missing = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest(null, null, "starter", "BR"),
            Bearer("pawel"));
        Assert.Equal(400, missing.Status);
        Assert.Equal("Missing subscriptionId.",
            Json(missing.Body).GetProperty("message").GetString());
        var invalidPlan = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest("pi_x", null, "nope", "BR"),
            Bearer("pawel"));
        Assert.Equal(400, invalidPlan.Status);
        // Succeeded PI for another tenant/amount must not activate this tenant.
        stripe.PaymentIntents["pi_other"] = new StripePaymentIntent("pi_other",
            "succeeded", 9700, "brl",
            new Dictionary<string, string>
                { ["tenant_id"] = "someone-else", ["plan_id"] = "starter" },
            "", null, null);
        var mismatch = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest("pi_other", null, "starter", "BR"),
            Bearer("pawel"));
        Assert.Equal("succeeded", Json(mismatch.Body).GetProperty("status").GetString());
        Assert.Equal("free", Json(mismatch.Body).GetProperty("plan").GetString());
        Assert.Equal("free", tenants.GetTenant(info.Id!)!.PlanId);
        // Unknown PI: Stripe error -> 502 {error}, as legacy.
        var unknown = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest("pi_missing", null, "starter", "BR"),
            Bearer("pawel"));
        Assert.Equal(502, unknown.Status);
        Assert.True(Json(unknown.Body).TryGetProperty("error", out _));
    }

    [Fact] public async Task VerifySubscriptionActivatesMatchingPlan()
    {
        var (svc, tenants, stripe) = Setup();
        var info = await Provision(svc);
        var starter = new PlanCatalog().FindPlan("starter", "BR")!;
        var periodEnd = DateTimeOffset.UtcNow.AddMonths(1);
        stripe.Subscriptions["sub_1"] = new StripeSubscription("sub_1", "active",
            false, periodEnd.ToUnixTimeSeconds(), "cus_1", "si_1",
            starter.StripePriceId, null,
            new Dictionary<string, string> { ["tenant_id"] = info.Id! });
        var wrongPlan = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest(null, "sub_1", "pro", "BR"),
            Bearer("pawel"));
        Assert.Equal("active", Json(wrongPlan.Body).GetProperty("status").GetString());
        Assert.Equal("free", Json(wrongPlan.Body).GetProperty("plan").GetString());
        var verified = await svc.VerifyPaymentAsync(info.Id!,
            new ReceptionistVerifyPaymentRequest(null, "sub_1", "starter", "BR"),
            Bearer("pawel"));
        Assert.Equal("active", Json(verified.Body).GetProperty("status").GetString());
        Assert.Equal("starter", Json(verified.Body).GetProperty("plan").GetString());
        var tenant = tenants.GetTenant(info.Id!)!;
        Assert.Equal("sub_1", tenant.StripeSubscriptionId);
        Assert.Equal("active", tenant.SubscriptionStatus);
        Assert.Equal(100, tenant.MinutesLimit);
        Assert.True(Math.Abs((tenant.PaidUntilUtc!.Value
            - periodEnd.UtcDateTime).TotalSeconds) < 2);
    }

    [Fact] public async Task CancelSubscriptionAtPeriodEnd()
    {
        var (svc, tenants, stripe) = Setup();
        var info = await Provision(svc);
        var tenant = tenants.GetTenant(info.Id!)!;
        tenant.PlanId = "starter";
        tenant.MinutesLimit = 100;
        tenant.StripeSubscriptionId = "sub_1";
        tenant.PaidUntilUtc = DateTime.UtcNow.AddDays(20);
        tenants.SaveTenant(tenant);
        stripe.Subscriptions["sub_1"] = new StripeSubscription("sub_1", "active",
            false, null, "cus_1", "si_1", "price_x", null,
            new Dictionary<string, string>());
        var r = await svc.CancelSubscriptionAsync(info.Id!, Bearer("pawel"));
        Assert.Equal(200, r.Status);
        var json = Json(r.Body);
        Assert.True(json.GetProperty("cancelled").GetBoolean());
        Assert.True(json.GetProperty("cancelAtPeriodEnd").GetBoolean());
        Assert.True(json.TryGetProperty("paidUntilUtc", out _));
        Assert.True(stripe.Subscriptions["sub_1"].CancelAtPeriodEnd);
        tenant = tenants.GetTenant(info.Id!)!;
        Assert.True(tenant.CancelAtPeriodEnd);
        Assert.Equal("starter", tenant.PlanId); // access until period end
        Assert.Equal("active", tenant.SubscriptionStatus);
    }

    [Fact] public async Task CancelOneOffPaymentEndsAccessNow()
    {
        var (svc, tenants, _) = Setup();
        var info = await Provision(svc);
        var tenant = tenants.GetTenant(info.Id!)!;
        tenant.PlanId = "starter";
        tenant.MinutesLimit = 100;
        tenant.StripeSubscriptionId = "pi_1"; // PIX one-off
        tenant.PaidUntilUtc = DateTime.UtcNow.AddDays(20);
        tenant.CurrentPeriodEndUtc = tenant.PaidUntilUtc;
        tenant.Config.Mode = "auto";
        tenants.SaveTenant(tenant);
        var r = await svc.CancelSubscriptionAsync(info.Id!, Bearer("pawel"));
        Assert.Equal(200, r.Status);
        var json = Json(r.Body);
        Assert.True(json.GetProperty("cancelled").GetBoolean());
        Assert.False(json.GetProperty("cancelAtPeriodEnd").GetBoolean());
        tenant = tenants.GetTenant(info.Id!)!;
        Assert.Equal("free", tenant.PlanId);
        Assert.Equal(15, tenant.MinutesLimit);
        Assert.Null(tenant.PaidUntilUtc);
        Assert.Null(tenant.StripeSubscriptionId);
        Assert.Equal("canceled", tenant.SubscriptionStatus);
        Assert.Equal("manual", tenant.Config.Mode);
        // Unauthorized cancel changes nothing.
        var denied = await svc.CancelSubscriptionAsync(info.Id!, Bearer("mallory"));
        Assert.Equal(401, denied.Status);
    }

    [Fact] public async Task CancelStripeFailureIs502AndKeepsPlan()
    {
        var (svc, tenants, _) = Setup();
        var info = await Provision(svc);
        var tenant = tenants.GetTenant(info.Id!)!;
        tenant.PlanId = "starter";
        tenant.StripeSubscriptionId = "sub_missing";
        tenants.SaveTenant(tenant);
        var r = await svc.CancelSubscriptionAsync(info.Id!, Bearer("pawel"));
        Assert.Equal(502, r.Status);
        Assert.True(Json(r.Body).TryGetProperty("error", out _));
        Assert.Equal("starter", tenants.GetTenant(info.Id!)!.PlanId);
    }

    [Fact] public async Task StripeRestPixFormAndParsingMatchLegacy()
    {
        var handler = new FakeHttpHandler((req, body) => FakeHttpHandler.Json(
            "{\"id\":\"pi_9\",\"status\":\"requires_action\",\"amount\":9700,"
            + "\"currency\":\"brl\",\"metadata\":{\"tenant_id\":\"t1\","
            + "\"plan_id\":\"starter\",\"tax_id\":\"123\"},"
            + "\"next_action\":{\"type\":\"pix_display_qr_code\","
            + "\"pix_display_qr_code\":{\"data\":\"000201pix\","
            + "\"image_url_png\":\"https://example.test/qr.png\","
            + "\"expires_at\":1893456000}}}"));
        var cfg = new LegacyConfig(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
                { ["Stripe_Account"] = "sk_test_fake" }).Build());
        var stripe = new StripeRestClient(new HttpClient(handler), cfg);
        var metadata = new Dictionary<string, string>
        {
            ["tenant_id"] = "t1", ["plan_id"] = "starter", ["tax_id"] = "123",
        };
        var pi = await stripe.CreatePixPaymentIntentAsync("cus_1", 9700, metadata,
            "Ana Silva", "ana@example.com");
        Assert.Equal("pi_9", pi.Id);
        Assert.Equal("000201pix", pi.PixCode);
        Assert.Equal("https://example.test/qr.png", pi.QrImageUrl);
        Assert.Equal(1893456000, pi.ExpiresAt);
        var form = System.Web.HttpUtility.ParseQueryString(handler.Requests[0].Body);
        Assert.Equal("9700", form["amount"]);
        Assert.Equal("brl", form["currency"]);
        Assert.Equal("cus_1", form["customer"]);
        Assert.Equal("pix", form["payment_method_types[0]"]);
        Assert.Equal("true", form["confirm"]);
        Assert.Equal("pix", form["payment_method_data[type]"]);
        Assert.Equal("Ana Silva", form["payment_method_data[billing_details][name]"]);
        Assert.Equal("ana@example.com", form["payment_method_data[billing_details][email]"]);
        Assert.Equal("t1", form["metadata[tenant_id]"]);
        Assert.Equal("123", form["metadata[tax_id]"]);
        var fetched = await stripe.GetPaymentIntentAsync("pi_9");
        Assert.Equal(9700, fetched.Amount);
        Assert.Equal("starter", fetched.Metadata["plan_id"]);
        Assert.Contains("/v1/payment_intents/pi_9", handler.Requests[1].Url);
    }
}
