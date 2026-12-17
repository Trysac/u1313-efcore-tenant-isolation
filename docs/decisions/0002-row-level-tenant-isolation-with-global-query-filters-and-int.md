# Row-level tenant isolation with global query filters and interceptors

Status: accepted (generated, pending human review)

## Context

Multitenant EF Core applications leak rows whenever a query, an include, a projection or raw SQL bypasses the tenant filter; applying the tenant by hand at every call site does not scale and cannot be verified.

## Decision

Mark tenant entities with ITenantOwned, hold the tenant in an AsyncLocal ambient scope (AmbientTenant), install a global query filter and a tenant index on every tenant entity via ModelBuilder.ApplyTenantIsolation, stamp inserts and reject cross-tenant inserts, updates and deletes in a TenantSaveChangesInterceptor, and reject raw SQL over tenant tables without the tenant column or a tenant-named parameter in a TenantCommandInterceptor. TenantLeakSuite seeds two tenants and exercises queries, includes, projections and raw SQL, and runs on SQLite in the local gates and on PostgreSQL in CI when POSTGRES_URL is set.

## Consequences

Filters fail closed: with no active tenant the filter matches no row and SaveChanges rejects every tenant-owned change. Raw SQL must mention the tenant column or carry a tenant-named parameter, which EF-generated SQL always does. The leak suite needs a user-provided context factory and seed, and its checks run as the first tenant after seeding both.
