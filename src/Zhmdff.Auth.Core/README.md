# Zhmdff.Auth.Core

**Version:** `5.0.0` | **Target Frameworks:** `net6.0;net8.0;net10.0` | **License:** MIT

Core domain models, DTOs, interfaces, configuration options, and utilities for the **Zhmdff.Auth** ecosystem.

**Zero ASP.NET Core dependency** — safe to reference from mobile (MAUI / Android / iOS), desktop, console, and shared class libraries.

## Installation

```bash
dotnet add package Zhmdff.Auth.Core
```

## What's Included

- **Entities:** `BaseAuthUser`, `ZhmdffAuthUser`, `Role`, `Permission`, `UserRole`, `RolePermission`, `RefreshToken`, `DeviceTrustToken`, `UserSocialAccount`, `PasswordResetOtp`, `PasswordHistory`, `AuditLog`
- **DTOs:** `RegisterRequest`, `LoginRequest`, `RefreshRequest`, `DeviceTokenRequest`, `ChangePasswordRequest`, `UpdateProfileRequest`, `ForgotPasswordRequest`, `VerifyResetCodeRequest`, `ResetPasswordRequest`, `MfaVerifyRequest`, `MfaEnableRequest`, `ConfirmEmailRequest`, `GoogleTokenRequest`, `AppleTokenRequest`, `UnlinkSocialRequest`, `ConfirmLinkRequest`, `UserDto`, `SocialAccountDto`, `PagedResult<T>`, `Result`, `Result<T>`
- **Interfaces:** `IAuthService<TUser>`, `IAdminService`, `IMailSender`, `ITokenGenerator`, `IPasswordHasher`, `ILockoutPolicy`, `IRegistrationPolicy<TUser>`, `IPermissionResolver`, `IClaimsTransformer`, `IUserClaimsEnricher`, `IAuditLogger`, `IAuthEventHandler`, `IOAuthProvider`, `IOneTimeTicketStore`, `ISocialTokenVerifier`, `IAuthEmailTemplates`, repository interfaces
- **Options:** `AuthPackageOptions` (with hierarchical JSON, flat JSON, and environment variable binding via `BindFromEnvironment`) and all sub-options (`JwtOptions`, `RefreshTokenOptions`, `DeviceTrustOptions`, `DatabaseOptions`, `OAuthOptions`, `PasswordOptions`, `PasswordResetOptions`, `LockoutOptions`, `AuditOptions`, `AuthCookieOptions`, `CorsOptions`, `RateLimitOptions`, `RoleOptions`, `SecurityHeadersOptions`, `SuperAdminOptions`, `EmergencyAccessOptions`, `RegisterOptions`)
- **Utilities:** `IdentifierHelper`, `InputValidator`, `OtpHelper`, `PasswordValidator`

## Related Packages

- **`Zhmdff.Auth.Infrastructure`** — EF Core data layer, repositories, and default service implementations (also zero ASP.NET Core dependency).
- **`Zhmdff.Auth`** — Full ASP.NET Core integration (Minimal API endpoints, middleware, JWT/CORS/rate-limit setup).

For complete setup instructions, configuration reference, and endpoint documentation, see the [`Zhmdff.Auth` README](https://www.nuget.org/packages/Zhmdff.Auth) or the [GitHub repository](https://github.com/zhmdff/AuthPackage).
