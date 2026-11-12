# net6 support — short design

Date: 2026-11-13. Status: approved by user ("yes proceed").

## Intent
Zhmdff.Auth.Core / Infrastructure / Auth should install and run in net6 apps. Today all are `net8.0` only. Why net6 is wanted was not stated; user chose to proceed after being told net6 is EOL (Nov 2024).

## Goals
- `<TargetFrameworks>net6.0;net8.0</TargetFrameworks>` on Core, Infrastructure, Auth.
- net8 behavior and public API unchanged.
- Tests run on both TFMs; CI installs net6 runtime.

## Non-goals / anti-goals
- No custom rate limiter for net6.
- No silent security downgrade on net6.
- Not touching the uncommitted 3.8/3.9 version bumps or `RevokeSessionsOnChange` work.
- Design project (`Zhmdff.Auth.Infrastructure.Design`) stays net8-only.

## Approaches considered
1. **Multi-target with `#if` fallbacks** — chosen (user approved). Least maintenance.
2. Separate net6 branch/package line — double backporting.
3. Don't support net6 — rejected by user.

## Design (findings from a scratch net6 build)
- **EF `ExecuteUpdateAsync` (EF7+)**: 4 sites in `RefreshTokenRepository.cs`, `DeviceTrustTokenRepository.cs`. net6 fallback: load entities + `SaveChangesAsync`. Keep semantics (revoke-all paths).
- **Rate limiting (`AddRateLimiter`, `RequireRateLimiting`, ASP.NET 7+)**: unavailable on net6. On net6, fail fast at startup if RateLimit is enabled; error says to disable explicitly or use reverse proxy / AspNetCoreRateLimit. (Builder's call: exact message and whether an explicit opt-out flag is needed.)
- **`MapGroup`** (3 uses), **`ConfigureHttpJsonOptions`** (1 use): `#if` with net6 equivalents (route prefixing; `Configure<JsonOptions>`).
- **C# 11**: set `LangVersion 11`; add polyfills for `RequiredMemberAttribute`, `CompilerFeatureRequiredAttribute` (~14 `required` members) on net6 only.
- **Packages per TFM**: EF Core family 6.0.36, Npgsql EF 6.0.29, JwtBearer/Google 6.0.36, `Microsoft.Extensions.*` 6.0.x (Options 6.0.1, Logging.Abstractions 6.0.4 required or NU1605). IdentityModel 7.6.3, MailKit, BCrypt, Otp.NET unchanged.
- **Tests**: per-TFM package conditions (EF InMemory/Sqlite, Mvc.Testing); run on net6 and net8.
- **CI**: add net6 runtime to setup-dotnet; run tests for both TFMs.

## Left to builder
- Exact fallback code for `ExecuteUpdateAsync`.
- Whether Auth project has further net6 errors (not compiled in scratch build; Infrastructure failed first).
- Possible EF6 vs EF8 behavior differences, found only by running tests on net6.
