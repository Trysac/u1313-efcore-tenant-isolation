# Testing

## Running

```sh
dotnet test tests/Library.Tests.csproj
dotnet test tests/Library.Tests.csproj --filter "Category=conformance"
```

## Policy

The test project is `tests/Library.Tests.csproj`; it references xUnit, FsCheck.Xunit, coverlet and the library. The visible tests use xUnit `[Fact]` methods; no property tests are present in the visible test files. Test classes and methods are not public API, and CS1591 is suppressed.

## Tiers

- SQLite tests: `tests/TenantIsolationTests.cs` exercises `QueryFilterHidesOtherTenants`, `SharedTablesAreNotFiltered`, `IncludesDoNotLeak`, `ProjectionsDoNotLeak`, `StampsTenantOnInsert` and `StampsTenantOnInsertAsync` against `ShopContext` created with `EnsureCreated`.
- PostgreSQL conformance: `tests/PostgresConformanceTests.cs` is marked `[Trait("Category", "conformance")]`. `LeakSuitePassesOnPostgres` reads `POSTGRES_URL`; when it is missing or whitespace, the test writes a warning and returns. Otherwise it deletes and creates the schema with `PostgresShopContext`, then runs `TenantLeakSuite` with `ShopSeed.SeedAsync` and asserts `TenantLeakReport.Passed`.

## Layout

Tests live in `tests/` in the namespace `Trysac.EfcoreTenantIsolation.Tests`. The files are `Library.Tests.csproj`, `TenantIsolationTests.cs`, `PostgresConformanceTests.cs` and an empty `ApiProbe.cs`. Fixtures and golden files under `tests/fixtures/**` are copied next to the test assembly.
