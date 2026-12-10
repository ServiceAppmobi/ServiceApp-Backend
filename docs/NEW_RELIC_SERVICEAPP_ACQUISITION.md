# ServiceApp acquisition telemetry – New Relic

This integration sends backend-confirmed acquisition events directly to New Relic Event API. It does not create, read, or modify SQL Server tables and does not change registration/request business logic.

## Runtime configuration

Set these environment variables on the IIS/EC2 application process (do not commit credentials):

- `NEW_RELIC_ACCOUNT_ID`: New Relic account ID.
- `NEW_RELIC_LICENSE_KEY`: New Relic ingest/license key (not a user API key).
- `NEW_RELIC_REGION`: `US` (default) or `EU`.

If the account ID or ingest key is missing, telemetry is silently disabled. A New Relic timeout or rejection never fails a customer API request.

## Events currently emitted

All events use the custom event type `ServiceAppAcquisition`:

- `sign_up`: after the customer registration repository reports success.
- `provider_registered`: after provider registration reports success.
- `request_created`: after the service request is created and its ID is returned by the repository.

No names, phone numbers, email addresses, street addresses, CRM IDs, or service request IDs are sent.

## Campaign metadata contract

When the Android app has parsed the Google Play Install Referrer and retained campaign metadata locally, send these optional HTTP headers on registration and service-request API calls:

| Header | New Relic attribute |
|---|---|
| `X-ServiceApp-Ref` | `ref` |
| `X-ServiceApp-UTM-Source` | `utmSource` |
| `X-ServiceApp-UTM-Medium` | `utmMedium` |
| `X-ServiceApp-UTM-Campaign` | `utmCampaign` |
| `X-ServiceApp-UTM-Content` | `utmContent` |
| `X-ServiceApp-UTM-Term` | `utmTerm` |
| `X-ServiceApp-App-Version` | `appVersion` |

Values are length-limited and treated as attribution metadata, not trusted identity. The backend emits conversion events only after its own registration/request operation succeeds. Android Install Referrer capture is not included in this backend-only change.

## Suggested NRQL widgets

Total conversions:
```sql
SELECT count(*) FROM ServiceAppAcquisition FACET eventName SINCE 30 days ago
```

Customer sign-ups by campaign:
```sql
SELECT count(*) FROM ServiceAppAcquisition
WHERE eventName = 'sign_up'
FACET utmSource, utmCampaign SINCE 30 days ago
```

Provider registrations by source:
```sql
SELECT count(*) FROM ServiceAppAcquisition
WHERE eventName = 'provider_registered'
FACET utmSource, utmCampaign SINCE 30 days ago
```

Requests by source:
```sql
SELECT count(*) FROM ServiceAppAcquisition
WHERE eventName = 'request_created'
FACET utmSource, utmCampaign SINCE 30 days ago
```

Daily conversion trend:
```sql
SELECT count(*) FROM ServiceAppAcquisition FACET eventName TIMESERIES 1 day SINCE 30 days ago
```

## Rollout

1. Configure the three environment variables on the backend host.
2. Deploy this backend change.
3. Confirm events appear in New Relic with the first real registration/request.
4. Add the Android Install Referrer parser and send the documented headers to complete campaign attribution.

This PR does not deploy to production and does not create the New Relic dashboard automatically; it supplies the backend event pipeline and ready-to-use NRQL for the dashboard.
