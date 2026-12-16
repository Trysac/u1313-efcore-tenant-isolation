# efcore-tenant-isolation

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![CI](https://github.com/Trysac/u1313-efcore-tenant-isolation/actions/workflows/ci.yml/badge.svg)](https://github.com/Trysac/u1313-efcore-tenant-isolation/actions/workflows/ci.yml)

Row-level multitenancy for EF Core with global query filters, interceptors and a tenant leak test suite

## Problem

Multitenant apps on EF Core leak data when a query forgets the tenant filter, an include crosses tenants or raw SQL bypasses filters. This library applies tenant filters and stamps automatically and ships a leak test suite. `ApplyTenantIsolation` installs a global query filter and a tenant index on every entity implementing `ITenantOwned`; `TenantSaveChangesInterceptor` stamps inserts and rejects cross-tenant writes; `TenantCommandInterceptor` rejects raw SQL over tenant tables unless the command carries a parameter bound to the active tenant.

## Install

The project packs as `Trysac.EfcoreTenantIsolation` version `0.1.0`. It targets .NET 10 and references `Microsoft.EntityFrameworkCore` 10.0.16, `Microsoft.EntityFrameworkCore.Sqlite` 10.0.16 and `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4. The repository does not upload to a package registry; build the package locally:

```sh
dotnet pack src/Library.csproj
```

Then reference the produced package:

```xml
<PackageReference Include="Trysac.EfcoreTenantIsolation" Version="0.1.0" />
```

## Usage

```csharp
using Microsoft.EntityFrameworkCore;
using Trysac.EfcoreTenantIsolation;

// In OnModelCreating: modelBuilder.ApplyTenantIsolation();
// In OnConfiguring: optionsBuilder.AddInterceptors(new TenantSaveChangesInterceptor(), new TenantCommandInterceptor(this));
using var scope = AmbientTenant.BeginScope("tenant-alpha");
using var db = new ShopContext();
db.Add(new Order());            // TenantId stamped on SaveChanges
var mine = db.Orders.ToList();  // filtered to tenant-alpha
db.SaveChanges();
```

`ShopContext` is your `DbContext`; `Order` implements `ITenantOwned`.

## Public API and limits

- `AmbientTenant`: `CurrentTenantId` returns the active tenant or null; `RequireCurrentTenantId()` returns it or throws `TenantIsolationException`; `BeginScope(string tenantId)` sets the `AsyncLocal` tenant until disposed and restores the previous value. `BeginScope` throws `ArgumentNullException` for null and `TenantIsolationException` when the length is outside 1..`MaxTenantIdLength` (128).
- `ITenantOwned`: `string TenantId { get; set; }`.
- `TenantModelBuilderExtensions.ApplyTenantIsolation(ModelBuilder)`: adds a global query filter and a `TenantId` index on every entity implementing `ITenantOwned`. The filter compares `TenantId` to the ambient tenant at execution time and matches no rows when no tenant is active. It throws `ArgumentNullException` for a null builder and `TenantIsolationException` when an `ITenantOwned` entity has no public `TenantId` property.
- `TenantSaveChangesInterceptor`: on `SaveChanges`/`SaveChangesAsync`, stamps an empty `TenantId` on added rows when a tenant is active; rejects an added row with another tenant or without an active tenant; rejects modified/deleted rows when no tenant is active, the original tenant differs from the active tenant, or the tenant value changes. All rejections throw `TenantIsolationException`.
- `TenantCommandInterceptor`: constructors `(IModel model, TenantIsolationOptions? options = null)` and `(DbContext context, TenantIsolationOptions? options = null)`; null arguments throw `ArgumentNullException`. On reader, scalar and non-query commands it rejects SQL over a tenant table unless a string parameter equals the active tenant. It skips commands starting with `CREATE`, `ALTER` or `DROP` (case-insensitive). The check is a lowercase substring test over table names and parameter values; it does not parse or rewrite SQL, and any string parameter equal to the active tenant satisfies it.
- `TenantIsolationOptions`: `TenantColumnName` is the constant `"TenantId"`; `RequireTenantColumnInRawSql` defaults to `true` and disables the command check when set to `false`.
- `TenantIsolationException`: stable `ErrorCode`/`Code` value `"tenant_isolation"`; constructors accept no message, a message, or a message and inner exception.
- `TenantLeakSuite`: constructor `(Func<string, DbContext> contextFactory, Func<DbContext, string, Task> seed)` throws `ArgumentNullException` for null arguments. `RunAsync(CancellationToken = default)` seeds `TenantA = "tenant-alpha"` and `TenantB = "tenant-beta"`, runs as `TenantA`, and checks queries, projections, collection includes to `ITenantOwned` targets, and raw SQL. It returns `TenantLeakReport` with `Failures` and `Passed`.

## How to verify

```sh
dotnet test tests/Library.Tests.csproj
dotnet test tests/Library.Tests.csproj --filter "Category=conformance"
```

The PostgreSQL conformance run needs `POSTGRES_URL` set to a connection string; without it the test writes a warning and returns.

## Documentation

- [Project record](docs/PROJECT.md)
- [Testing](docs/TESTING.md)
- [Security](docs/SECURITY.md)
- [Architecture](docs/ARCHITECTURE.md) and [stack](docs/STACK.md)

## License

[MIT](LICENSE) (c) 2026 Miguel Gomez
