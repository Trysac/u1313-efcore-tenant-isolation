# Project record

## Objective

Row-level multitenancy for EF Core with global query filters, interceptors and a tenant leak test suite.

## Scope

In scope: the public API in `src/` — `AmbientTenant`, `ITenantOwned`, `TenantModelBuilderExtensions.ApplyTenantIsolation`, `TenantSaveChangesInterceptor`, `TenantCommandInterceptor`, `TenantIsolationOptions`, `TenantIsolationException`, `TenantLeakSuite` and `TenantLeakReport`. The SQLite tests in `tests/TenantIsolationTests.cs` run offline; the PostgreSQL conformance test runs only when `POSTGRES_URL` is set and otherwise skips with a visible warning. The project is MIT-licensed and packable as `Trysac.EfcoreTenantIsolation` 0.1.0.

Out of scope: authentication, authorization, tenant provisioning or mapping users to tenants; database-per-tenant or schema-per-tenant strategies; SQL parsing or rewriting; protection for entities that do not implement `ITenantOwned`; protection for direct ADO.NET access outside EF Core interceptors; and package-registry upload.

## Timeline

| Date | Event |
|---|---|
| 2026 | Repository created from the factory utility template. |
| 2026-12-15 | EF Core dependencies pinned to 10.0.16 and the Npgsql provider to 10.0.4. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric | Value |
|---|---|
| Tokens (input / output) | 3677979 / 385607 |
| Hours (human) | pending measurement |
| Cost (USD) | 2.9864 |

## Factory run u1313 (measured from API usage)

| Date (UTC) | Phase | Model | Batch | Input | Output | Cache write | Cache read | Cost (USD) |
|---|---|---|---|---|---|---|---|---|
| 2026-12-16 | generation | glm-5.3 | yes | 4561 | 0 | 0 | 0 | 0.0064 |
| 2026-12-16 | generation | glm-5.3 | yes | 4608 | 0 | 0 | 0 | 0.0065 |
| 2026-12-16 | generation | glm-5.3 | yes | 4608 | 0 | 0 | 0 | 0.0065 |
| 2026-12-16 | generation | glm-5.3 | yes | 4433 | 128000 | 0 | 0 | 0.5694 |
| 2026-12-16 | generation | glm-5.3 | yes | 4433 | 36455 | 0 | 0 | 0.1666 |
| 2026-12-16 | generation | glm-5.3 | yes | 4433 | 55187 | 0 | 0 | 0.2490 |
| 2026-12-16 | fix-1 | glm-5.3 | no | 228974 | 50435 | 0 | 858112 | 0.7656 |
| 2026-12-16 | fix-2 | glm-5.3 | no | 90433 | 34460 | 0 | 259648 | 0.3457 |
| 2026-12-16 | fix-3 | glm-5.3 | no | 71610 | 4013 | 0 | 137920 | 0.1538 |
| 2026-12-16 | fix-4 | glm-5.3 | no | 111920 | 13725 | 0 | 184640 | 0.2651 |
| 2026-12-16 | audit | deepseek-v4.1-flash-1017 | no | 215013 | 37697 | 0 | 1044480 | 0.1160 |
| 2026-12-16 | fix-1 | glm-5.3 | no | 132314 | 11518 | 0 | 292480 | 0.3120 |
| 2026-12-16 | docs | deepseek-v4.1-flash-1017 | no | 23359 | 14117 | 0 | 0 | 0.0239 |

Total: $2.9864. Prices: huawei line, as measured by its adapter. Providers serve the current version of each model id, so the date tells which version answered; versions, launch stages and price sources per line are in the factory's model register (docs/MODELS.md).

### Run summary

| Field | Value |
|---|---|
| Configuration | config-1 |
| Generation model | glm-5.3 |
| Generation effort | low |
| Fix rounds | 1 |
| Elapsed (queue to ready) | 1471.9 min |

| Round | Gate results |
|---|---|
| 0 | format failed, format ok, lint ok, semgrep ok, tests ok, docs ok, secrets ok, audit ok, osv ok |
| 1 | format failed, format ok, lint ok, semgrep ok, tests ok, docs ok, secrets ok, audit ok, osv ok |
| 2 | format ok, lint failed |
| 3 | format ok, lint ok, semgrep ok, tests failed |
| 4 | format ok, lint ok, semgrep ok, tests failed |
