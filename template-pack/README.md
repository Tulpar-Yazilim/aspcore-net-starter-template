# Tulpar ASP.NET Core Starter Templates

A **layered CQRS Web API template** for .NET 10+, featuring:

- **5-layer architecture**: Core → Entities → DataAccess → Business → WebAPI
- **CQRS + MediatR**: Request/handler pattern with auto-registration
- **Autofac AOP**: Declarative cross-cutting concerns (validation, caching, transactions, authorization)
- **MongoDB**: Document database with generic repository pattern
- **JWT Authentication**: Bearer token auth with configurable claims-based authorization
- **Hangfire**: Scheduled job processing (MongoDB/PostgreSQL/MSSQL/in-memory storage)
- **SignalR**: Real-time communication hub (WebSocket support)
- **OpenAPI/Scalar**: Interactive API docs with live examples
- **Rate Limiting**: Per-IP request throttling (100 req/min global, 10 req/min auth endpoints)
- **Dependency Injection**: Autofac with auto-wiring of handlers/validators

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
dotnet build
dotnet watch run --project ./WebAPI/WebAPI.csproj
```

Then visit:
- API docs: https://localhost:5001/scalar
- OpenAPI spec: https://localhost:5001/openapi/v1.json
- Hangfire dashboard: https://localhost:5001/jobs (basic auth from `appsettings.json`)

## Branding Options

| Flag | Default | Purpose |
|------|---------|---------|
| `--ApiTitle` | Tulpar Software Starter | OpenAPI/Scalar title and app name |
| `--CompanyName` | Tulpar Yazilim | Contact name in OpenAPI, Hangfire dashboard |
| `--CompanyDomain` | tulparyazilim.com.tr | JWT issuer/audience, docs URLs |
| `--ApiVersionHeader` | x-tulpar-software-api-version | HTTP header for versioning (e.g., `x-mycompany-api-version: 1.0`) |
| `--HubPath` | tulpar-app | SignalR endpoint (e.g., `/hub/mycompany-live`) |

## Project Structure

```
├── Core/              # Framework utilities: caching, logging, validation, results pattern
├── Entities/          # Domain models and DTOs
├── DataAccess/        # MongoDB repositories (IDocumentDbRepository<T>)
├── Business/          # CQRS handlers, validators, DI setup, Hangfire jobs
└── WebAPI/            # ASP.NET Core host: controllers, middleware, OpenAPI config
```

## Key Files to Customize

1. **Branding**: `WebAPI/appsettings.json` (JWT key, MongoDB URI, Hangfire creds)
2. **Features**: Add new CQRS handlers under `Business/Handlers/<Feature>/Commands|Queries/`
3. **Auth**: JWT claims configured in `TokenOptions`; per-operation authorization in `[SecuredOperation]` aspects
4. **Jobs**: Register recurring Hangfire jobs in `WebAPI/Startup.cs` `AddRecurringJobs()`
5. **SignalR**: Extend `Business/Hubs/TulparHub.cs` for real-time features

## Development

```bash
# Build
dotnet build

# Run with hot reload
dotnet dev-certs https --trust  # one-time
dotnet watch run --project ./WebAPI/WebAPI.csproj

# Docker
docker build -t myapi . && docker run -p 8080:80 myapi

# Publish to production
dotnet publish WebAPI/WebAPI.csproj -c Release -o ./publish
```

## Learn More

- See `CLAUDE.md` for architecture deep-dive, startup config, CQRS patterns, and conventions
- .NET 10 documentation: https://learn.microsoft.com/en-us/dotnet/
- MediatR: https://github.com/jbogard/MediatR
- Autofac: https://autofac.readthedocs.io/
- MongoDB C# driver: https://www.mongodb.com/docs/drivers/csharp/

## License

See the LICENSE file in the repository.
