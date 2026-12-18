# AI Receptionist AWS runtime notes

The Receptionist module is hosted inside the existing ServiceApp Windows/IIS mobile API
environment, not in the separate Node.js Elastic Beanstalk sample environment.

Runtime configuration supports both Web.config appSettings and environment variables:
- Gemini: GEMINI_API_KEY
- Twilio account: Integrations__Twilio__AccountSid / TWILIO_ACCOUNT_SID
- Twilio auth token: Integrations__Twilio__AuthToken / TWILIO_AUTH_TOKEN
- Twilio caller ID: Integrations__Twilio__FromPhoneNumber / TWILIO_PHONE_NUMBER

Behind the AWS load balancer, use X-Forwarded-Host / X-Forwarded-Proto or HostUrl
to construct the public HTTPS webhook and WSS Media Streams URLs.

Do not deploy the full mobile API just to install the Receptionist add-on. The
minimal add-on consists of ServiceApp.Receptionist.dll in bin/ and
TwilioMediaStreamHandler.ashx under Areas/api/Receptionist/.


IIS deployment prerequisites (existing WebService):
- Deploy to the active IIS site's physical path (currently `C:\\staging`), not the inactive legacy `C:\\inetpub\\wwwroot` copy.
- Keep `system.webServer/webSocket enabled="true"` in Web.config and install the Windows Server IIS WebSocket Protocol feature (`Web-WebSockets`).
- Install only `ServiceApp.Receptionist.dll` into `bin/` and `TwilioMediaStreamHandler.ashx` into `Areas/api/Receptionist/`; do not replace the full Web.config or the rest of the application.
