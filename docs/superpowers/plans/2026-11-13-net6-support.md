# net6 Support Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Zhmdff.Auth.Core / Infrastructure / Auth build and run on both net6.0 and net8.0, with net8 behavior unchanged.

**Architecture:** Multi-target `net6.0;net8.0`. net6-only package pins via TFM-conditioned `ItemGroup`s. Post-net6 APIs get `#if NET7_0_OR_GREATER` (or `#if NET6_0`) fallbacks; the one capability with no net6 equivalent (built-in rate limiter) fails fast at startup when enabled.

**Tech Stack:** .NET SDK 8 (builds net6 targets), EF Core 6.0.36 on net6, xUnit, Sqlite in-memory for tests.

**Spec:** `docs/superpowers/specs/2026-11-13-net6-support-design.md`

## Global Constraints

- TargetFrameworks exactly `net6.0;net8.0` on Core, Infrastructure, Auth (and Sample + tests, Task 1). `Zhmdff.Auth.Infrastructure.Design` stays `net8.0`.
- net6 pins: EF Core family (`Microsoft.EntityFrameworkCore`, `.Relational`, `.Sqlite`, `.SqlServer`, `.Design`) 6.0.36; `Npgsql.EntityFrameworkCore.PostgreSQL` 6.0.29; `Microsoft.AspNetCore.Authentication.JwtBearer` and `.Google` 6.0.36; `Microsoft.Extensions.Options` 6.0.1; `Microsoft.Extensions.Logging.Abstractions` 6.0.4; other `Microsoft.Extensions.*` 6.0.0 (Configuration 6.0.1). net8 pins stay as they are today.
- Unchanged on both TFMs: IdentityModel 7.6.3, System.IdentityModel.Tokens.Jwt 7.6.3, MailKit 4.16.0, BCrypt.Net-Next 4.0.3, Otp.NET 1.4.1.
- Add `<LangVersion>11</LangVersion>` (raw string literal at `ResetService.cs:166`) and `<CheckEolTargetFramework>false</CheckEolTargetFramework>` to the three src projects.
- Do not edit package `<Version>` values or the uncommitted `RevokeSessionsOnChange` work; commit only files this plan names.
- net8 public API and behavior unchanged; the full existing test suite must stay green on net8 after every task.

## Review Focus

- `RevokeAllForUserAsync` / `RevokeFamilyAsync` must not touch other users' or other families' tokens (Task 2 test).
- Already-revoked tokens must keep their original `RevokedAt` (Task 2 test).
- net6 + `RateLimit.EnableRateLimiting=true` must throw at startup with an actionable message, never silently run without protection (Task 3 test).
- net6 + `EnableRateLimiting=false` (the default) must start with no error (Task 3 test).
- `/auth` anonymous endpoints stay anonymous and `/auth` + `/admin` authorized endpoints stay authorized on net6 after the MapGroup shim (Task 4 test).

---

### Task 1: Multi-target src, Sample and tests

**Files:**
- Modify: `tests/AuthPackage.Tests/Zhmdff.Auth.Tests.csproj`, `src/Zhmdff.Auth.Sample/Zhmdff.Auth.Sample.csproj`, `src/Zhmdff.Auth.Core/Zhmdff.Auth.Core.csproj`, `src/Zhmdff.Auth.Infrastructure/Zhmdff.Auth.Infrastructure.csproj`, `src/Zhmdff.Auth/Zhmdff.Auth.csproj`

**Interfaces:**
- Produces: all three build for `net6.0` and `net8.0`; `dotnet build -f net6.0` shows only the known post-net6 API errors listed below (Tasks 2-4 remove them).

- [ ] **Step 1:** Replace `<TargetFramework>net8.0</TargetFramework>` with `<TargetFrameworks>net6.0;net8.0</TargetFrameworks>` in the three csproj; add the LangVersion and CheckEolTargetFramework properties from Global Constraints.
- [ ] **Step 2:** Make each existing net8 `PackageReference` conditional on `'$(TargetFramework)' == 'net8.0'` and add a parallel `net6.0` `ItemGroup` with the Global Constraints pins. Packages with identical versions on both TFMs stay unconditional.
- [ ] **Step 3:** Run `dotnet build src/Zhmdff.Auth/Zhmdff.Auth.csproj -c Release -f net8.0` → Expected: succeeds, 0 errors.
- [ ] **Step 4:** Run `dotnet build src/Zhmdff.Auth/Zhmdff.Auth.csproj -c Release -f net6.0` → Expected: no NU1605/restore errors. Remaining errors are only: `ExecuteUpdateAsync` (4, Infrastructure), plus whatever Auth reports once Infrastructure compiles. Record any error class not covered by Tasks 2-4 in the plan as a new task before continuing.
- [ ] **Step 5:** Set `<TargetFrameworks>net6.0;net8.0</TargetFrameworks>` on tests and Sample; TFM-condition test packages: net6 uses `Microsoft.AspNetCore.Mvc.Testing` 6.0.36, `Microsoft.EntityFrameworkCore.InMemory` and `.Sqlite` 6.0.36, `Microsoft.Extensions.Options` 6.0.1; net8 keeps today's versions; xUnit/Moq/Test.Sdk unchanged. If Sample needs more than trivial edits for net6, keep Sample net8-only, put the tests that need it behind `#if NET8_0_OR_GREATER`, and ledger that ruling.
- [ ] **Step 6:** Run `dotnet build tests/AuthPackage.Tests -f net8.0` → Expected: 0 errors; net6 test build is expected to fail until Tasks 2-4 land (same known errors). Do NOT run net6 tests yet.
- [ ] **Step 7:** `git add` the csproj files; `git commit -m "build: multi-target net6.0 and net8.0"`.

### Task 2: `ExecuteUpdateAsync` fallback (EF 6)

**Files:**
- Modify: `src/Zhmdff.Auth.Infrastructure/Repositories/RefreshTokenRepository.cs` (`RevokeFamilyAsync`, `RevokeAllForUserAsync`), `src/Zhmdff.Auth.Infrastructure/Repositories/DeviceTrustTokenRepository.cs` (`RevokeAsync`, `RevokeAllForUserAsync`)
- Test: `tests/AuthPackage.Tests/Repositories/TokenRevocationTests.cs` (create; match namespace/usings of neighboring test files)

**Interfaces:**
- Consumes: existing `RefreshTokenRepository<TUser>`, `DeviceTrustTokenRepository<TUser>`, `AuthDbContext<TUser>`.
- Produces: unchanged public signatures. Behavior contract on both TFMs: matching rows get `IsRevoked=true`, `RevokedAt=DateTime.UtcNow`; `RevokeAllForUserAsync(userId, reason)` on refresh tokens also sets `ReplacedByToken=reason`; non-matching and already-revoked rows are untouched; change is persisted when the method returns.

- [ ] **Step 1: Write failing tests** (xUnit, Sqlite in-memory connection, because EF InMemory does not support `ExecuteUpdateAsync`), each asserting by re-querying with a fresh context:
  - `RevokeAllForUserAsync_RevokesOnlyThatUsersActiveTokens`
  - `RevokeAllForUserAsync_SetsReplacedByTokenToReason`
  - `RevokeAllForUserAsync_KeepsOriginalRevokedAtOfAlreadyRevokedTokens`
  - `RevokeFamilyAsync_RevokesOnlyThatFamily`
  - `Device_RevokeAsync_RevokesOnlyThatId`
  - `Device_RevokeAllForUserAsync_RevokesOnlyThatUser`
- [ ] **Step 2:** Run `dotnet test tests/AuthPackage.Tests -f net8.0 --filter TokenRevocationTests` → Expected: PASS on net8 (they pin existing behavior; this also proves the tests are correct before the fallback exists).
- [ ] **Step 3:** In each of the 4 methods keep the current `ExecuteUpdateAsync` call under `#if NET7_0_OR_GREATER` and add an `#else` branch: load matching entities with `ToListAsync()`, set the same properties, `await _context.SaveChangesAsync()`. Note the known difference in a code comment: the fallback also flushes other pending tracked changes on the context.
- [ ] **Step 4:** Run `dotnet build src/Zhmdff.Auth.Infrastructure -c Release -f net6.0` → Expected: 0 errors.
- [ ] **Step 5:** Commit `src/.../Repositories/*.cs` and the new test file: `feat: net6 fallback for bulk token revocation`.

### Task 3: Rate limiting and JSON options on net6

**Files:**
- Modify: `src/Zhmdff.Auth/Extensions/AuthServiceCollectionExtensions.cs` (`AddAuthRateLimiting`, line ~112), `src/Zhmdff.Auth/Extensions/AuthMiddlewareExtensions.cs` (~line 55), `src/Zhmdff.Auth/Extensions/AuthEndpointExtensions.cs` (line ~25)
- Modify: `src/Zhmdff.Auth/Extensions/AuthServiceCollectionExtensions.cs:54` (JSON options)
- Test: `tests/AuthPackage.Tests/RateLimitingNet6Tests.cs` (create)

**Interfaces:**
- Produces: on net6, `AddAuthRateLimiting(this IServiceCollection, AuthPackageOptions)` throws `InvalidOperationException` when `options.RateLimit.EnableRateLimiting` is true, message containing `Auth:RateLimit:EnableRateLimiting` and `AUTH_RATELIMIT_ENABLED` and naming reverse proxy / AspNetCoreRateLimit as alternatives; when false it does nothing. net8 unchanged.

- [ ] **Step 1: Write failing tests**, guarded `#if NET6_0`:
  - `Enabled_Throws_WithActionableMessage` (assert exception type and the two key names in message)
  - `Disabled_DoesNotThrow`
  And a net8-guarded `Enabled_RegistersRateLimiter_OnNet8` asserting no exception.
- [ ] **Step 2:** Run `dotnet test tests/AuthPackage.Tests -f net6.0 --filter RateLimitingNet6Tests` → Expected: FAIL (net6 test project may still fail to build until Task 4 lands; for the RED check use `-f net8.0` for the net8 test and accept the net6 build failure as the RED for the net6 tests).
- [ ] **Step 3:** Wrap the `AddRateLimiter` body in `#if NET7_0_OR_GREATER` with the `#else` throwing as specified; wrap `app.UseRateLimiter()` and `group.RequireRateLimiting("AuthPolicy")` in `#if NET7_0_OR_GREATER`.
- [ ] **Step 4:** Replace `services.ConfigureHttpJsonOptions(opt => ...)` (line 54) with `services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(opt => ...)`, same body, no `#if`.
- [ ] **Step 5:** Run `dotnet test tests/AuthPackage.Tests -f net8.0` → Expected: PASS (full suite). net6 tests run after Task 4.
- [ ] **Step 6:** Commit: `feat: net6 rate-limit fail-fast and JSON options compat`.

### Task 4: `MapGroup` shim for net6

**Files:**
- Create: `src/Zhmdff.Auth/Extensions/Net6/EndpointGroup.cs` (whole file under `#if !NET7_0_OR_GREATER`)
- Modify: `src/Zhmdff.Auth/Extensions/AuthEndpointExtensions.cs:17,27`, `src/Zhmdff.Auth/Endpoints/AdminEndpoints.cs:28`
- Test: `tests/AuthPackage.Tests/EndpointGroupNet6Tests.cs` (create)

**Interfaces:**
- Produces: `internal static class EndpointGroupExtensions { public static EndpointGroup MapGroupCompat(this IEndpointRouteBuilder, string prefix) }` returning `EndpointGroup`, which implements `IEndpointRouteBuilder` and `IEndpointConventionBuilder`. On net7+ `MapGroupCompat` is a thin wrapper over `MapGroup` (so call sites use one name on both TFMs; return type there is `RouteGroupBuilder`; use `var` at call sites and helper parameters typed `IEndpointRouteBuilder`). On net6 the group owns one custom `EndpointDataSource` whose endpoints are the `RouteEndpoint`s mapped through it, rebuilt with `RoutePatternFactory.Combine(prefix, pattern)` and the group's conventions (`WithMetadata`, `RequireAuthorization`, `AllowAnonymous`) applied to each.
- This is the riskiest task; budget a spike. If a custom-data-source shim proves unreliable, stop and report instead of improvising (fallback: drop group-level metadata and apply it per endpoint).

- [ ] **Step 1: Write failing tests** (guarded `#if NET6_0`, using a `WebApplicationFactory`/`TestServer` on a tiny host that maps one `GET /ping` into `MapGroupCompat("/auth")` with `AllowAnonymous` and one into `MapGroupCompat("/admin").RequireAuthorization()`):
  - `Group_AppliesPrefix` (`GET /auth/ping` → 200, `GET /ping` → 404)
  - `Group_AllowAnonymous_IsApplied` (no credentials → 200)
  - `Group_RequireAuthorization_IsApplied` (no credentials → 401)
- [ ] **Step 2:** Run on `-f net6.0` → Expected: FAIL (type missing).
- [ ] **Step 3:** Implement `EndpointGroup` and `MapGroupCompat` per Interfaces; replace the three `MapGroup` calls with `MapGroupCompat`.
- [ ] **Step 4:** Run `dotnet build src/Zhmdff.Auth -c Release` (both TFMs) → Expected: 0 errors; then `dotnet test tests/AuthPackage.Tests` (both TFMs, needs net6 runtime) → Expected: all PASS, including Task 3's net6 rate-limit tests. Any net6-only failure is an EF 6 vs 8 difference: fix in src with `#if` or list it in the final report.
- [ ] **Step 5:** Commit: `feat: net6 MapGroup shim for /auth and /admin endpoints`.

### Task 5: CI and docs

**Files:**
- Modify: `.github/workflows/ci.yml`, `.github/workflows/release.yml`, `README.md`

- [ ] **Step 1:** In both workflows' `setup-dotnet` steps provide both runtimes (`dotnet-version: |` listing `6.0.x` and `8.0.x`); keep `dotnet test` running all TFMs.
- [ ] **Step 2:** In `README.md` add a short "net6 support" section: supported on net6.0 and net8.0; net6 is end-of-life; on net6 the built-in rate limiter is unavailable and `Auth:RateLimit:EnableRateLimiting=true` throws at startup (use a reverse proxy or `AspNetCoreRateLimit`); bulk revocation on net6 flushes pending tracked changes.
- [ ] **Step 3:** Run `dotnet pack src/Zhmdff.Auth/Zhmdff.Auth.csproj -c Release -o <scratch>` → Expected: succeeds, nupkg contains `lib/net6.0` and `lib/net8.0` and per-TFM dependency groups.
- [ ] **Step 4:** Commit: `ci: test net6.0 and net8.0; document net6 limitations`.

---

## Self-review notes

- Spec coverage: multi-target (T1), ExecuteUpdate (T2), rate limiting (T3), MapGroup (T5), JSON options (T4), packages/LangVersion (T1), tests+CI (T6, T7), Design stays net8 (unchanged, never touched).
- **Spec correction:** the spec lists ~14 `required` members needing polyfills. A re-check found none are `required` keyword members (the grep matched error-message strings), so no polyfills. `ConfigureHttpJsonOptions` needs no `#if` (T4). Rate limiting only fails when enabled, and it defaults to false.

- **Merge (user request):** old Task 4 folded into Task 3, old Task 6 into Task 1, old Tasks 5/7 renumbered 4/5.
