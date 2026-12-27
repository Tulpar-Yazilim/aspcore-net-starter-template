# AGENTS.md

Guidance for people and coding agents working in this repository.

## Commands

```bash
docker compose up -d --wait                                  # PostgreSQL for development
dotnet watch run --project WebAPI                            # https://localhost:5001/scalar, applies migrations
dotnet build                                                 # also rewrites openapi/v1.json: commit it
dotnet test                                                  # needs Docker; starts its own PostgreSQL
dotnet run --project Tests -- -class Tests.ErrorTests        # one test class (-method for one test)

dotnet tool restore                                          # once, for dotnet ef
dotnet ef migrations add <Name> -p DataAccess -s WebAPI      # after changing an entity or its configuration
ADMIN_PASSWORD='...' dotnet run --project WebAPI -- create-admin <username>
```

Done means: `dotnet build` without new warnings and `dotnet test` green.

## Structure

`WebAPI → Business → DataAccess → Core`. A project may only use the ones to its right.

| Project | Contains |
| --- | --- |
| `Core` | Entities, DTOs, exceptions, permissions, `CurrentUser`, message codes, integrations |
| `DataAccess` | `AppDbContext`, entity configurations, migrations |
| `Business` | Request handlers, validators, pipeline behaviours, sessions and credentials, jobs, SignalR hub. DI: `Business/Startup.cs` |
| `WebAPI` | Controllers, error responses, authentication, middleware order (`Startup.cs`), commands (`Program.cs`) |
| `Tests` | HTTP tests against the real API and database, plus `ConventionTests` for the rules below |

## Adding a feature

1. Entity in `Core/Entities/Concrete`, derived from `BaseEntity`. Configuration in `DataAccess/Concrete/Configurations`,
   derived from `BaseConfiguration<T>`. A `DbSet` in `AppDbContext`. Then add a migration.
2. Request and handler in `Business/Handlers/<Feature>/{Commands,Queries}/<Action>/`: `IRequest<T>`, or `IRequest` when
   there is nothing to return. Handlers and validators are registered by assembly scan.
3. Say who may send it: `[AdminOnly]` or `[RequiresPermission(Permissions.X)]` on the **request** class. If any signed-in
   user may, add it to the list in `ConventionTests`; a test fails until you do one of these.
4. An `AbstractValidator<TRequest>` in `<Feature>/ValidationRules`. It runs by itself.
5. A controller action that only sends the request. It needs a token unless it has `[AllowAnonymous]`. Do not give a
   `[FromQuery]` parameter the name of one of its properties: ASP.NET then ignores the whole query string.
6. A test over HTTP for the normal case and for each way it can be refused.

`Business/Handlers/Translates` and `WebAPI/Controllers/TranslatesController.cs` are a complete, small example.

## Rules

**Errors.** Handlers return the value and throw for everything else: `NotFoundException`, `ConflictException`,
`BadRequestException`, ... (`Core/Exceptions`) with a code from `Core/Constants` (`Messages.AccountNotFound`). Do not
return result wrappers, catch exceptions in controllers or write error bodies yourself. Every error response, including
401, 404 and 429 from the framework, comes from `ApiProblem.WriteAsync`:

```json
{ "status": 400, "title": "Bad Request", "code": "ValidationFailed", "detail": "Validation failed",
  "correlationId": "…", "errors": { "username": [{ "code": "UsernameEmpty", "message": "Username empty" }] } }
```

Clients branch on `code`, so never rename one. `detail` and `message` are translated from the `Translates` table by
`Accept-Language`; without a row, the code is shown as words. Unexpected exceptions become a generic 500, details go to
the log.

**Data.** Inject `AppDbContext`; there are no repositories. One `SaveChangesAsync` is one transaction. The context sets
`UpdatedAt`, turns `Remove` into a soft delete, hides deleted rows, writes the audit log, and rejects lost updates (409).
`ExecuteUpdate` and `ExecuteDelete` skip all of that: use them only for sessions and counters. Put `[NotAudited]` on
properties that hold secrets. Let a unique index decide about duplicates; a prior check is only for a nicer code. Page
lists with `ToPagedAsync`.

**Identity.** Get the caller from `CurrentUser`, never from the request body. Role and permissions are read from the
database on every request, so do not put them in the token. New permissions are constants in `Core/Security/Permissions`.
Whatever takes access away from an account must call `SessionService.RevokeAllAsync` before saving.
Report signs of an attack with `SecurityLog`: rejected credentials, a locked account and a reused refresh token are
logged with account and IP address. Nobody is told unless you set alerts on its `SecurityEvent` field.
Encrypt secrets the API must read again with `SecretProtector`; hash all others.

`Account.Email` is always a confirmed address: only `AccountLinkService` may lead to a change of it. Its links die when
the password or address changes. A mailbox replaces the password but never the second factor.

**Integrations.** Mail and SMS calls return once the other side has accepted the message and throw otherwise. SMS has no
provider yet: `SmsServiceManager` logs in Development and fails elsewhere. Mail needs `EmailConfiguration` and, for
account links, `AccountLinks` with the client's pages; development mail arrives at http://localhost:8025. Work that
should not delay the response goes to `BackgroundQueue`, or to Hangfire if it must survive a restart.

<!--#if (UseRabbitMq)-->
**Queue.** `QueueMessageAsync` returns once the broker has stored the message. To read the queue, derive from
`MqConsumer` and register it with `AddHostedService`.

<!--#endif -->
<!--#if (UsePurchases)-->
**Purchases.** A validated store purchase is not yet a new one: save its transaction id under a unique index before
granting anything.

<!--#endif -->
**Telemetry.** `OTEL_EXPORTER_OTLP_ENDPOINT` turns on traces, metrics and logs; `docker-compose.yml` has a viewer. Never
put a secret in a log text or a URL path: both are exported.

**SignalR.** Reach users with `ISignalRClientHelper`; a user can have several devices. `SessionMaintenanceService`
closes connections within 30 seconds after their session ends and deletes expired sessions.

**Cache.** Use `HybridCache` inside a handler, after authorization, and put everything the result depends on in the key.

**Configuration.** `appsettings.json` holds no secrets. `appsettings.Development.json` works with `docker-compose.yml`
as it is. Elsewhere set `ConnectionStrings__Postgres`, `TokenOptions__SecurityKey` and `Encryption__Key`; without them
the app refuses to start (`SecretsGuard`). Extend the guard with every new required secret. The token key can be replaced
at any time (it signs everyone out); replacing the encryption key makes stored authenticator secrets unreadable.
The API document and Scalar are served in Development only.

**Middleware order** in `WebAPI/Startup.cs` is deliberate; the comments there say why. `SecurityBlockMiddleware` rejects
curl and similar user agents, so probe the API with `curl -A Mozilla/5.0`. `/live` and `/ready` are exempt.

**Packages.** MediatR stays at 12.5.0, the last Apache-2.0 release. CI treats warnings as errors.

## Deployment

The image listens on 8080 as a non-root user. For each release, first run `dotnet WebAPI.dll migrate`, then start the
new version. Behind a proxy, list its address in `ForwardedHeaders__KnownProxies__0`; otherwise all clients share the
proxy's rate limit. Several instances need `ConnectionStrings__Redis`, shared storage for `wwwroot/media`, and a SignalR
backplane.

<!--#if (UsePurchases || UseNotifications)-->
Google and Firebase service account files go in `WebAPI/credentials`, named like the `.example` files there, never in
`wwwroot`. Git, the image and the template package leave them out: mount them at `/app/credentials`.
<!--#endif -->
