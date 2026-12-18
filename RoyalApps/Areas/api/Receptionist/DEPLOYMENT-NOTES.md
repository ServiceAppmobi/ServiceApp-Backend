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
