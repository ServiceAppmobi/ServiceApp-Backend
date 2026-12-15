# Elastic Beanstalk deployment (Windows / IIS)

Artifact from `build-backend.yml` is the contents of
`RoyalApps/obj/Release/Package/PackageTmp` (Web.config, Global.asax, bin/, Areas/...).
That alone is not an EB source bundle. Package it:

```powershell
.\deploy\package-eb.ps1 -PackageTmp <extracted-artifact-dir> -Out serviceapp-eb.zip
```

Resulting bundle root: `aws-windows-deployment-manifest.json`, `site.zip`
(PackageTmp contents), `.ebextensions/`. The manifest deploys `site.zip`
via msDeploy to Default Web Site root `/`.

Before deploying confirm in AWS (eu-west-2): environment serving
api-mobile-eu.propertiesplatform.com, Windows/IIS platform, current
application version for rollback. Deploy to a clone/staging first,
smoke-test, then production. After deploy:
POST /api/tenants/provision without key must return 401/400 (not 404/timeout);
GET /api/Account/Token must stay 405.
