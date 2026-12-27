# Tulpar ASP.NET Core Starter Templates

A **layered CQRS Web API template** for .NET 11+, featuring:

- **4-layer architecture**: Core → DataAccess → Business → WebAPI
- **CQRS + MediatR**: handlers and validators are picked up automatically; authorization and validation run in the pipeline
- **PostgreSQL + EF Core**: migrations, soft delete, optimistic concurrency and an audit log
- **One error format**: `application/problem+json` with stable codes, translated texts and a correlation id
- **Sign-in**: JWT with revocable sessions, rotating refresh tokens, two-factor authentication with recovery codes, password reset by mail, lockout and permissions
- **Security**: attacks logged with account and address, encrypted authenticator secrets, security headers; outside Development the app refuses to start without its secrets
- **Hangfire**: scheduled jobs (PostgreSQL, SQL Server or in-memory storage)
- **SignalR**, **OpenAPI/Scalar**, **rate limiting**, health checks, non-root Docker image
- **OpenTelemetry**: traces, metrics and logs once a collector is configured
- **Tests and CI**: integration tests over HTTP against a real database, and rules checked by convention tests
- **AGENTS.md**: the architecture and rules, written for people and coding agents

## Quick Start

```bash
# Install the template
dotnet new install Tulpar.AspCore.Templates

# Create a new API
dotnet new tulpar-aspcore -n MyCompanyApi

# Or with custom branding
dotnet new tulpar-aspcore -n MyCompanyApi \
  --ApiTitle "My Company API" \
  --CompanyName "My Company Inc" \
  --CompanyDomain "mycompany.com" \
  --ApiVersionHeader "x-mycompany-api-version" \
  --HubPath "mycompany-live"

cd MyCompanyApi
docker compose up -d --wait
dotnet watch run --project ./WebAPI/WebAPI.csproj
```

Then visit:
- API docs: https://localhost:5001/scalar
- OpenAPI spec: https://localhost:5001/openapi/v1.json
- Hangfire dashboard: https://localhost:5001/jobs (when `TaskSchedulerOptions:Enabled` is true)

## Branding Options

| Flag | Default | Purpose |
|------|---------|---------|
| `--ApiTitle` | Tulpar Software Starter | OpenAPI/Scalar title and app name |
| `--CompanyName` | Tulpar Yazilim | Contact name in OpenAPI, Hangfire dashboard |
| `--CompanyDomain` | tulparyazilim.com.tr | JWT issuer/audience, docs URLs |
| `--ApiVersionHeader` | x-tulpar-software-api-version | HTTP header for versioning (e.g., `x-mycompany-api-version: 1.0`) |
| `--HubPath` | tulpar-app | SignalR endpoint (e.g., `/hub/mycompany-live`) |

## Optional modules

All are included by default. Turn off what the project does not need; its code, packages, settings and tests are left
out. The first build then updates `openapi/v1.json`: commit it.

| Option | Contains |
| --- | --- |
| `--UseElasticsearch false` | Elasticsearch client |
| `--UseRabbitMq false` | RabbitMQ publisher and consumer |
| `--UsePurchases false` | App Store and Google Play receipt validation |
| `--UseNotifications false` | Firebase and Expo push notifications |

## Project Structure

```
├── Core/              # Framework utilities, plus domain models and DTOs under Core/Entities
├── DataAccess/        # AppDbContext, entity configurations, migrations
├── Business/          # CQRS handlers, validators, DI setup, Hangfire jobs
├── WebAPI/            # ASP.NET Core host: controllers, error handling, middleware, OpenAPI config
└── Tests/             # HTTP tests against a PostgreSQL container
```

See `AGENTS.md` in the generated project for how to add a feature, the rules and deployment.

## License

See the LICENSE file in the repository.
