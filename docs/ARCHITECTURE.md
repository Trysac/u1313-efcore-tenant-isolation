# Architecture

## Purpose

`Trysac.EfcoreTenantIsolation` is a small .NET 10 library built on EF Core 10: Row-level multitenancy
for EF Core with global query filters, interceptors and a tenant leak test suite

## Shape

```text
caller code --> namespace Trysac.EfcoreTenantIsolation (src/)
                    |
                    +-- model builder extension (ApplyTenantIsolation) and interceptors
                    +-- AmbientTenant: the active tenant flows through AsyncLocal
                    +-- TenantLeakSuite: seeds two tenants and reports every leak
```

- **Public API**: every `public` type and member of the assembly. `internal` types may change
  without a major version.
- **Errors**: a tenant isolation violation throws `TenantIsolationException` (stable code
  `tenant_isolation`); null arguments throw `ArgumentNullException`. The Library never writes to
  the console or exits.
- **Dependencies**: `Microsoft.EntityFrameworkCore` 10; the SQLite and PostgreSQL providers are
  referenced by the tests. The active tenant is ambient state held in an `AsyncLocal`, so it flows
  with the asynchronous execution context.

## Quality contract

`scripts/Check/` is the single definition of the gates; `fabrica.json` tells the factory and CI how
to run it. See [TESTING.md](TESTING.md).

## Decisions

Architecture decisions are recorded in [decisions/](decisions/) as numbered ADRs.
