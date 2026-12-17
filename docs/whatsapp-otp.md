# WhatsApp OTP for registration codes (SMS fallback)

`POST Register/AccountVerification` now tries a Twilio WhatsApp **authentication
template** first and falls back to the existing Twilio SMS on missing config or
any WhatsApp failure. No app/design changes; the endpoint, request, response
(204 / error) and rate limiting are unchanged. The code itself is never logged.

## Behaviour

- WhatsApp is used only when `WhatsAppOtpEnabled=true` **and**
  `TwilioAccountSid`, `TwilioAuthToken`, `TwilioWhatsAppFrom` and
  `WhatsAppAuthTemplateSid` are all set (non-empty, not `REPLACE_ON_SERVER`).
- Otherwise behaviour is exactly as before: SMS only.
- If WhatsApp sending fails (HTTP error, timeout, invalid number), the same
  code is sent by SMS immediately.
- Sending uses the Twilio REST API (`Messages.json` with `ContentSid` +
  `ContentVariables`) because the bundled Twilio SDK 5.37.1 predates
  ContentSid support. No Twilio Verify (no extra $0.05/verification fee).

## Config keys (server `Web.config` appSettings)

| Key | Value |
|---|---|
| `WhatsAppOtpEnabled` | `true` to enable, anything else = SMS only |
| `TwilioWhatsAppFrom` | WhatsApp Business sender number, E.164, e.g. `+19546338254` (must be WhatsApp-enabled in Twilio) |
| `WhatsAppAuthTemplateSid` | Content SID (`HX...`) of the approved authentication template |
| `WhatsAppOtpCodeVariable` | Template variable holding the code, default `1` |

Existing `TwilioAccountSid` / `TwilioAuthToken` are reused. Release builds
write `REPLACE_ON_SERVER` placeholders for the new keys, so live server values
must be merged in on deploy (same fix-forward as other secrets).

## What Pawel must set up in Twilio / Meta (one-time)

1. Twilio Console -> Messaging -> Senders -> WhatsApp senders: register/verify
   the WhatsApp Business number (Meta Business verification may be required).
   The current SMS number can be used only if it is WhatsApp-enabled there.
2. Twilio Console -> Messaging -> Content Template Builder: create an
   **Authentication** template (one-time passcode, copy-code button) in the
   needed languages (at least PT/ES/EN) and wait for Meta approval.
3. Copy the template's Content SID (`HX...`).
4. On the server, set the four keys above (`WhatsAppOtpEnabled=true`,
   sender number, Content SID, variable `1`) and recycle the app pool.
5. Test registration with a WhatsApp number, then with WhatsApp disabled /
   wrong template SID to confirm SMS fallback still delivers the code.

Until step 4, nothing changes for users: codes keep going by SMS.
