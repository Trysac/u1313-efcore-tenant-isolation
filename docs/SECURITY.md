# Security notes

## Threat model

`Trysac.EfcoreTenantIsolation` is an EF Core library and performs no I/O of its own. Isolation depends on the caller using `ApplyTenantIsolation`, registering `TenantSaveChangesInterceptor` and `TenantCommandInterceptor`, and running work inside `AmbientTenant.BeginScope`.

Defended:

- Global query filters on every entity implementing `ITenantOwned` compare `TenantId` with `AmbientTenant.CurrentTenantId` at execution time; with no active tenant the comparison against a non-null `TenantId` returns no rows. The model extension also adds a `TenantId` index.
- `TenantSaveChangesInterceptor` stamps an empty `TenantId` on inserted rows when a tenant is active, rejects inserts that name another tenant or occur with no active tenant, and rejects updates/deletes with no active tenant, a different original tenant, or a changed tenant value.
- `TenantCommandInterceptor` intercepts reader, scalar and non-query commands. With the default `RequireTenantColumnInRawSql = true`, if the command text contains a table name from an `ITenantOwned` entity (case-insensitive substring), the command is rejected unless it has a string parameter whose value equals the active tenant. Commands starting with `CREATE`, `ALTER` or `DROP` are skipped.

Not defended:

- The raw-SQL check does not parse or rewrite SQL. Any string parameter equal to the active tenant satisfies it, even if the SQL does not filter on `TenantId`; a tenant-blind query with such a parameter can still read other tenants.
- The raw-SQL check only covers commands that pass through the EF Core command interceptor. Direct ADO.NET access, separate connections, migrations and schema statements (`CREATE`/`ALTER`/`DROP`) are outside it.
- Tables whose entities do not implement `ITenantOwned` are shared and are not filtered.
- The library does not authenticate callers or verify that a caller may act as a tenant. Any code that calls `AmbientTenant.BeginScope` with a tenant identifier can act as that tenant.
- The library has no database-level row security, no database-per-tenant or schema-per-tenant support, and no cross-process isolation beyond the `AsyncLocal` flow.
- `AmbientTenant.BeginScope` validates only null and length 1..128; it does not validate tenant existence.

## Publishing

The project is packable (`IsPackable` is `true`, version `0.1.0`) but the repository does not upload it to a package registry. Publishing to nuget.org requires an account and an API key, which are not stored in the repository.
