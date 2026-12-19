# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```bash
dotnet build
dotnet test                                                        # everything; integration tests need Docker running
dotnet test tests/UrlShortener.UnitTests                           # unit tests only, no Docker
dotnet test --filter "FullyQualifiedName~UrlRulesTests"            # one class
dotnet test --filter "FullyQualifiedName~Usa_el_alias_cuando_viene" # one test

docker compose up --build                                          # everything, API on http://localhost:8080 (needs .env)
docker compose up -d sqlserver redis                               # infrastructure only, then:
dotnet run --project src/UrlShortener.Api
```

Nothing secret is in the repo: compose reads `.env` (template in `.env.example`), and `dotnet run` outside Docker reads user-secrets (setup in the README). Both ways of running the API use port 8080, so don't run them together. Swagger is at `/swagger` (Development only); sample requests are in `src/UrlShortener.Api/requests.http`.

## Architecture

.NET 8 / C# 12, Clean Architecture: `Api` → `Infrastructure` → `Application` → `Domain`. Shared build properties (target framework, nullable) live in `Directory.Build.props`, not in the csproj files.

- Use cases are plain handler classes in `Application/ShortUrls` (no MediatR), registered by hand in `Application/DependencyInjection.cs` and injected directly into the Minimal API endpoints.
- The ports that Infrastructure implements are all in `Application/Abstractions/Contracts.cs`. Implementations are `internal` (visible to the test project through `InternalsVisibleTo`). Unit tests use the in-memory fakes in `Fakes.cs`. Integration tests run the real `Program.cs` against SQL Server and Redis containers (Testcontainers) shared through `ApiFixture`; isolate each test with its own codes and API key, or with its own database via `CreateApi` when it needs an empty one.
- Expected failures are returned as `Result<T>` with an `Error` from the `Errors` catalog (both convert implicitly). `ToProblem` in `ShortUrlEndpoints.cs` maps `ErrorType` to an HTTP status; a new `ErrorType` needs a case there or it becomes a 500. Exceptions are for broken invariants (`DomainException`) and the unexpected.
- Get the current time from the injected `TimeProvider`; tests depend on it.

### Code generation (spans Domain, Application and Infrastructure)

`SqlSequenceIdGenerator` takes a block of 1000 IDs from a SQL `SEQUENCE` and hands them out in memory. It must stay a singleton, and the sequence increment and block size share the `BlockSize` constant; if they diverge, replicas get overlapping IDs. `ShortCodeEncoder` then applies an affine permutation mod 62^7 and encodes to 7 base62 characters. Its multiplier and offset are per-deployment configuration (`Shortener:CodeMultiplier` / `CodeOffset`, generated with `codes generate`); the API refuses to start without a valid pair. Changing them on a deployment with data can make new codes collide with existing ones.

Generated codes and custom aliases share one key space (`ShortUrl.Code`, the primary key). Uniqueness is enforced by the insert itself: `TryAddAsync` returns `false` on a duplicate key, which means a conflict for aliases and a retry with a new ID for generated codes.

### API keys and ownership

Creating links and reading stats require an `X-Api-Key` header; redirects are public. `ApiKeyAuthenticationHandler` (Api) puts the key's ID in the `NameIdentifier` claim, and endpoints pass it to the handlers. Stats return `LinkNotFound` for links owned by another key, so ownership never leaks.

Keys are managed only from the command line (`api-keys create|revoke <name>`, handled in `Program.cs` before the server starts); there is deliberately no HTTP endpoint. Only the SHA-256 hash is stored. `ShortUrl.ApiKeyId` is null only for links that predate API keys, and the first key ever created claims them, in a serializable transaction in `ApiKeyRepository`.

Middleware order matters: authentication, then rate limiter (partitions by key, or by IP when unauthenticated), then authorization.

### Redirect path

`GET /{code}` checks the code format, then Redis, then SQL (cache-aside). Creating a link also pre-warms the cache. Constraints to preserve:

- Redis errors are logged and swallowed in `RedisShortUrlCache`; a Redis outage must never break a redirect.
- Cache TTL never outlives the link's expiration. Nothing invalidates cache entries, because links are currently immutable; adding edit or delete requires adding invalidation.
- Codes are case-sensitive. The `Code` column uses a BIN2 collation for this, since SQL Server's default is case-insensitive. EF's change tracker still compares string keys case-insensitively on SQL Server, so read links with `AsNoTracking` and don't load codes differing only in case into one tracking context.
- Redirects are 302, not 301, so browsers don't cache them and click analytics see every visit.
- `/{code}` is a root-level catch-all, so any new top-level route must also be added to `ReservedAliases` in `UrlRules.cs`.

### Click tracking and stats

`ResolveShortUrlHandler` only enqueues a `ClickEvent` into `ChannelClickQueue` (bounded, in memory; drops clicks when full rather than slowing redirects). `ClickFlushService` drains it every 2 seconds in batches of up to 500. Its writes deliberately don't use `stoppingToken`, so shutting down mid-batch doesn't lose clicks; they get 10 seconds to finish. Failed batches are logged and not retried.

Only the referer's host is stored, for privacy. `Clicks.Code` has no foreign key on purpose and must keep the same BIN2 collation as `ShortUrls.Code`. Stats group days in the optional `timeZone` (IANA name, default UTC) and fill empty days with zeros. SQL groups by quarter hour and `ClickRepository` folds those into local days, so all time zone logic stays in `TimeZones.cs`, including days whose midnight is skipped or repeated by DST. `datetime2` values come back from SQL with `Kind` unspecified, so mark them as UTC before returning them in JSON.

### Database schema

EF Core migrations live in `Infrastructure/Persistence/Migrations` and are applied at startup by `InitializeDatabaseAsync`. After changing the model, add one (`MigrationTests` fails otherwise):

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/UrlShortener.Infrastructure --startup-project src/UrlShortener.Infrastructure --output-dir Persistence/Migrations
```

Infrastructure is its own startup project here because `DesignTimeDbContextFactory` lives there; it has no connection string, so commands that connect need `--connection`. Databases created earlier with `EnsureCreated` need `scripts/baseline-migrations.sql` once, or startup fails because the tables already exist.

## Conventions

Comments, user-facing error messages and test names are in Spanish (test names as `Frase_con_guiones_bajos`); identifiers and error codes (`alias.taken`) are in English.
