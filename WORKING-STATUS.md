# ServiceApp backend working copy

This directory is the source copy extracted from `Service App.zip`.

## Deployment facts

- Solution: `iZarzadca.sln`
- Main mobile API project: `RoyalApps/iZarzadca.csproj`
- Target framework: .NET Framework 4.6.1
- Hosting model: ASP.NET MVC/Web API on IIS
- AWS region: `eu-west-2`
- Production load balancer: `eu-mobile-prod-lb`
- Production target group: `eu-mobile-prod-tg`
- Public API hostname: `api-mobile-prod.propertiesplatform.com`

## Current limitation

The project cannot be built or hosted as the legacy .NET Framework application on macOS alone. Build and publish must run on Windows with Visual Studio/MSBuild and IIS, or through a Windows-based CI/CD pipeline.

AWS CLI is installed on the Mac, but an authenticated AWS profile is required before deployment commands can be run.

## Deployment rule

Do not upload this source directory directly to IIS. Build and publish `RoyalApps` first, keep the previous deployment as a rollback package, then deploy the generated IIS package to the mobile environment.