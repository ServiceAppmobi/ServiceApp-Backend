# Elastic Beanstalk deployment (Windows / IIS)

## Supported deployment artifact

The `build-backend.yml` workflow publishes the precompiled FileSystem
publish folder at `artifact/RoyalApps` (Web.config, Global.asax, bin/, Areas/...).
This is **not** MSBuild `PackageTmp`.

Build the plain Elastic Beanstalk source bundle from that publish folder:

```powershell
.\deploy\package-eb.ps1 -PackageTmp .\artifact\RoyalApps -Out serviceapp-eb.zip
```

The resulting ZIP has the published site files at its root plus
`.ebextensions/`. It must **not** contain
`aws-windows-deployment-manifest.json` or `site.zip`. The package script
removes those legacy MSDeploy wrapper files and verifies the final ZIP.

## Do not use the legacy manifest/MSDeploy bundle

The legacy manifest deployment invokes the Windows/IIS install script in the
staging directory. That script's old Web.config merge replaced the complete
`appSettings` node with the previous live node. Any new keys in the build
artifact were silently discarded. This caused `PushNotificationAdapter`
construction to fail when push-notification settings were absent, preventing
Web API controllers (including Account/Login token handling) from being created.

Use `deploy/merge-live-webconfig.ps1` for key-by-key configuration merging
when a live Web.config copy is available. It preserves live secrets and
environment-specific values while retaining new keys from the new publish
configuration. Never replace the complete `appSettings` section with an
older live section.

## Pre-deployment checks

1. Confirm in AWS `eu-west-2` that the target is the environment serving
   `api-mobile-eu.propertiesplatform.com` and record its current version for rollback.
2. Confirm the publish artifact contains `Web.config`, `Global.asax`,
   compiled `bin/` assemblies, global resources, and the Receptionist handler.
3. Run `deploy/package-eb.ps1`; do not upload `PackageTmp` or the legacy
   manifest/site.zip bundle.
4. Preserve the live connection strings, Stripe/Twilio/Gemini settings, APNS/Firebase
   paths, and runtime assets. Never commit certificates or Firebase service-account
   files to Git.
5. Deploy to staging/clone and smoke-test before production.

## Post-deployment smoke tests

- `GET /api/Account/healthCheck` returns HTTP 200.
- `GET /api/Account/Token` returns HTTP 405 (the token action is POST-only).
- `POST /api/tenants/provision` without its key returns 401/400, not 404/timeout.
- Confirm `ServiceApp-Framework` is started, the target group is healthy, and EB is Green.
