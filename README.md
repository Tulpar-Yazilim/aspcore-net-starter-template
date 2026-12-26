# Tulpar ASP.NET Core Starter

Layered CQRS Web API for .NET 11 with PostgreSQL. Needs the .NET 11 SDK and Docker.

```bash
docker compose up -d --wait
dotnet dev-certs https --trust          # once
dotnet watch run --project WebAPI       # https://localhost:5001/scalar
dotnet test
```

Create the first admin with `ADMIN_PASSWORD='...' dotnet run --project WebAPI -- create-admin <username>`.

[AGENTS.md](AGENTS.md) describes the architecture, the rules and how to add a feature or deploy.

# Use as a `dotnet new` Template

This repository is also a `dotnet new` template, so you can scaffold a fresh
Web API solution from it.

## Install

From a local clone (the template tracks the repo, so edits here update it):

```bash
dotnet new install .
```

Or install a packaged version (see *Packaging* below):

```bash
dotnet new install ./nupkg/Tulpar.AspCore.Templates.2.0.0.nupkg
```

## Create a project

```bash
dotnet new tulpar-aspcore -n ShopApp        # creates ./ShopApp with ShopApp.sln
dotnet new tulpar-aspcore -n ShopApp --ApiTitle "Shop API" --CompanyName "Globex" --CompanyDomain "globex.example" --ApiVersionHeader "x-shop-api-version" --HubPath "shop-live" # creates ./ShopApp with ShopApp.sln fully branded
```

`-n` (the project name) renames the solution and assigns a fresh
`SolutionGuid` and per-project `UserSecretsId` so each generated app has its
own user-secrets store. The layer projects (`Core`, `DataAccess`,
`Business`, `WebAPI`) keep their names by design. Packages are restored
automatically after creation.

Short names: `tulpar-aspcore` or `TulparAspCoreStarter`.

### Branding options

The default branding can be overridden at creation time (all optional; defaults
keep the Tulpar branding):

| Option | Default | Replaces |
| --- | --- | --- |
| `--ApiTitle` | `Tulpar Software Starter` | OpenAPI/Scalar title and `GlobalConfig.ApplicationName` |
| `--CompanyName` | `Tulpar Yazilim` | OpenAPI contact name and Hangfire dashboard title |
| `--CompanyDomain` | `tulparyazilim.com.tr` | JWT issuer/audience and contact/terms/licence URLs |
| `--ApiVersionHeader` | `x-tulpar-software-api-version` | API-version request header name |
| `--HubPath` | `tulpar-app` | SignalR endpoint segment (`/hub/<HubPath>`) |

```bash
dotnet new tulpar-aspcore -n Acme \
  --ApiTitle "Acme Commerce API" \
  --CompanyName "Acme Inc" \
  --CompanyDomain "acme.io" \
  --ApiVersionHeader "x-acme-api-version" \
  --HubPath "acme-realtime"
```

### Optional modules

All are included by default. Turn off what the project does not need; its code, packages, settings and tests are left
out. The first build then updates `openapi/v1.json`: commit it.

| Option | Contains |
| --- | --- |
| `--UseElasticsearch false` | Elasticsearch client |
| `--UseRabbitMq false` | RabbitMQ publisher and consumer |
| `--UsePurchases false` | App Store and Google Play receipt validation |
| `--UseNotifications false` | Firebase and Expo push notifications |

(The internal `TulparHub` SignalR class name is not parameterized; rename it
manually if desired — only the public `/hub/<HubPath>` route is templated.)

## Uninstall / update

```bash
dotnet new uninstall <path-or-package-id>   # e.g. the repo path, or Tulpar.AspCore.Templates
```

## Packaging (for sharing / a NuGet feed)

```bash
dotnet pack template-pack/Tulpar.AspCore.Templates.csproj -o ./nupkg
# then `dotnet nuget push` the .nupkg to your feed, or install it locally
```

The template definition lives in `.template.config/template.json`; the
packaging project is `template-pack/Tulpar.AspCore.Templates.csproj` (it is
deliberately not part of `TulparSoftwareStarter.sln`).

# Upgrading from 1.x

2.0 is a new starting point; there is no automatic upgrade for existing projects. What changed for clients:

- Successful responses contain the value itself, without the `success`/`data`/`messages` wrapper. Actions without a
  result return 204.
- Errors are `application/problem+json` with a stable `code`, and use 401, 403, 404, 409 and 429 where 1.x sent 400.
- Ids are UUIDs. The database is PostgreSQL; MongoDB data is not migrated.
- `refresh-token` takes only the refresh token, and each one works once. `setup-two-factor` and `verify-two-factor` need
  a signed-in user; `login` takes the code in `twoFactorCode`. `delete-profile` is a signed-in `POST` with a body.
  `reset-password` is for admins; owners use `forgot-password` and `reset-forgotten-password`.
- `validate-apple-receipt` and `validate-google-receipt` need a signed-in user and no longer take `username`.
