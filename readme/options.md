# Zhmdff.Auth Configuration Options

**Zhmdff.Auth** uses an Environment-First configuration model. You can configure the package using:
1.  **Environment Variables** (OS-level or via a `.env` file).
2.  **`IConfiguration`** providers (e.g., `appsettings.json`).
3.  **Fluent API** overrides during the `AddAuthPackage` registration.

Environment variables take precedence over `appsettings.json`, and both are superseded by any values set via the fluent API.

---

## 🔑 Core Settings

These settings are essential for the overall behavior of the package.

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_PROJECT_ID` | `ProjectId` | `""` | A unique identifier for your project. This is included in JWT claims to isolate sessions between different applications. |
| `AUTH_ENV_SECRET` | `EnvSecret` | `""` | A secret string used to verify the integrity of the environment configuration. While not directly used in the current version, it's reserved for future security enhancements. |
| `AUTH_FRONTEND_URL` | `FrontendUrl` | `""` | The base URL of your frontend application. This is used for OAuth redirects and in the body of password reset emails. |

---

## 🛡 Authentication & JWT

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_JWT_SECRET` | `Jwt.SecretKey` | `""` | **[CRITICAL]** The 32+ character signing key for your HS256 JWTs. |
| `AUTH_JWT_ISSUER` | `Jwt.Issuer` | `""` | The `iss` (issuer) claim added to tokens. |
| `AUTH_JWT_AUDIENCE` | `Jwt.Audience` | `""` | The `aud` (audience) claim added to tokens. |
| `AUTH_JWT_EXP_MINUTES` | `Jwt.ExpiryMinutes`| `60` | The lifespan of the Access Token in minutes. |
| `AUTH_REFRESH_TOKEN_EXP_DAYS`| `RefreshToken.ExpiryDays`| `7` | The lifespan of the Refresh Token in days. |
| `AUTH_TOKEN_CLEANUP_INTERVAL_HOURS`| `RefreshToken.TokenCleanupIntervalHours`| `24` | The interval in hours at which the token cleanup background service runs. |

---

## 🗄 Database Configuration

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_DB_PROVIDER` | `Database.Provider` | `"mssql"` | Can be `postgres` or `mssql`. This determines which EF Core driver is used. |
| `AUTH_DB_CONNECTION_STRING`| `Database.ConnectionString`| `""` | The full connection string for your database. |
| `AUTH_DB_MIGRATIONS_ASSEMBLY`| `Database.MigrationsAssembly`| `null` | The name of the assembly that contains your EF Core migrations. This is important for applying migrations automatically. |

---

## 📝 Registration Policy

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_REGISTER_ALLOW_ANONYMOUS`| `Register.AllowAnonymous`| `true` | If `true`, anyone can register for an account. If `false`, only SuperAdmins can create new users. |

---

## 🔒 Password Policy

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_PASSWORD_MIN_LENGTH` | `Password.MinLength` | `8` | The minimum number of characters required for a password. |
| `AUTH_PASSWORD_REQUIRE_UPPERCASE`| `Password.RequireUppercase`| `true` | Requires at least one uppercase letter [A-Z]. |
| `AUTH_PASSWORD_REQUIRE_LOWERCASE`| `Password.RequireLowercase`| `true` | Requires at least one lowercase letter [a-z]. |
| `AUTH_PASSWORD_REQUIRE_DIGIT` | `Password.RequireDigit` | `true` | Requires at least one number [0-9]. |
| `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR`| `Password.RequireSpecialChar`| `false` | Requires at least one special character (e.g., `!@#$%^&*`). |
| `AUTH_BCRYPT_WORK_FACTOR` | `Password.BcryptWorkFactor`| `11` | The work factor (cost) for BCrypt hashing. A higher number (e.g., 12-14) is strongly recommended for production services requiring higher security. Adjust based on your server performance. |

---

## 🚫 Account Lockout

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_LOCKOUT_MAX_ATTEMPTS` | `Lockout.MaxFailedAttempts`| `5` | The maximum number of failed login attempts before an account is locked. |
| `AUTH_LOCKOUT_MINUTES` | `Lockout.LockoutMinutes`| `15` | The duration of the account lockout in minutes. |

---

## 🎭 Role Options

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_ROLE_ALLOW_MULTIPLE`| `Role.AllowMultipleRoles`| `false` | If `false`, users can only have one role. Assigning a new one will replace the old one. |
| `AUTH_PERMISSION_CACHING_ENABLED`| `Role.EnablePermissionCaching`| `false` | If `true`, enables internal in-memory caching for user roles and permissions (10-minute TTL) during login. |

---

## 📧 Password Reset & Email

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_PASSWORD_RESET_ENABLED` | `PasswordReset.Enabled` | `true` | A master toggle for the entire forgot/reset password flow. |
| `AUTH_MAIL_PROVIDER` | `PasswordReset.MailProvider`| `"mailgun"`| The email service provider. Can be `mailgun`, `brevo`, `smtp`, or `gmail`. |
| `AUTH_BREVO_API_KEY` | `PasswordReset.BrevoApiKey` | `""` | Your API Key for Brevo. |
| `AUTH_SMTP_HOST` | `PasswordReset.Smtp.Host` | `""` | SMTP Server host. |
| `AUTH_SMTP_PORT` | `PasswordReset.Smtp.Port` | `587` | SMTP Server port. |
| `AUTH_SMTP_USER` | `PasswordReset.Smtp.Username` | `""` | SMTP Username. |
| `AUTH_SMTP_PASSWORD` | `PasswordReset.Smtp.Password` | `""` | SMTP Password. |
| `AUTH_SMTP_USE_SSL` | `PasswordReset.Smtp.UseSsl` | `true` | Use SSL/TLS for SMTP. |
| `AUTH_MAILGUN_DOMAIN` | `PasswordReset.MailgunDomain`| `""` | Your sending domain for Mailgun. |
| `AUTH_MAILGUN_API_KEY` | `PasswordReset.MailgunApiKey`| `""` | Your Private API Key for Mailgun. |
| `AUTH_MAILGUN_FROM` | `PasswordReset.FromAddress` | `null` | The "From" display name and email address. |
| `AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES`| `PasswordReset.OtpExpiryMinutes`| `10` | The validity window for a one-time password. |

---

## 🌐 Google Social Login

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_GOOGLE_ENABLED` | `Google.Enabled` | `false` | Enable or disable the Google OAuth authentication scheme. |
| `AUTH_GOOGLE_CLIENT_ID` | `Google.ClientId` | `""` | Your Google Cloud Console Client ID. |
| `AUTH_GOOGLE_CLIENT_SECRET` | `Google.ClientSecret` | `""` | Your Google Cloud Console Client Secret. |
| `AUTH_GOOGLE_REDIRECT_URI` | `Google.RedirectUri` | `null` | Optional override for the Google redirect URI. |

---

## ⚡ Rate Limiting

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_RATELIMIT_ENABLED` | `RateLimit.EnableRateLimiting`| `true` | Enable brute-force protection middleware on the authentication endpoints. |
| `AUTH_RATELIMIT_PERMIT_LIMIT` | `RateLimit.PermitLimit` | `10` | The number of requests allowed per window. |
| `AUTH_RATELIMIT_WINDOW_SECONDS`| `RateLimit.WindowSeconds`| `60` | The period in seconds for the request limit. |
| `AUTH_RATELIMIT_QUEUE_LIMIT` | `RateLimit.QueueLimit` | `0` | The number of requests to queue when the limit is hit. |

---

## 🌎 CORS Configuration

The package automatically configures a CORS policy named `"ZhmdffAuthCors"`.

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_CORS_ALLOWED_ORIGINS` | `Cors.AllowedOrigins` | `FrontendUrl`| A comma-separated list of allowed origins. |
| `AUTH_CORS_ALLOW_ANY_ORIGIN`| `Cors.AllowAnyOrigin` | `false` | If `true`, allows any origin. This is **DANGEROUS** for production environments. |

---

## 🛡 Security Headers

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_SECURITY_HEADERS_ENABLED`| `SecurityHeaders.Enable` | `true` | If `true`, the package will inject security headers like HSTS, X-Frame-Options, and CSP. |
| `AUTH_SECURITY_HEADERS_CSP` | `SecurityHeaders.ContentSecurityPolicy`| `"default-src 'self'"`| A custom Content Security Policy string. |

---

## 🚀 SuperAdmin Seeding

Used for the initial deployment to guarantee at least one user has access.

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS`| `SuperAdmin.CreateIfNotExists`| `true` | If `true`, the application will check on startup and create the SuperAdmin if they are missing. |
| `AUTH_SUPERADMIN_USERNAME`| `SuperAdmin.Username` | `"zhmdff"` | The username for the initial admin account. |
| `AUTH_SUPERADMIN_EMAIL` | `SuperAdmin.Email` | `"zhmdff@gmail.com"` | The email for the initial admin account. |
| `AUTH_SUPERADMIN_PHONE` | `SuperAdmin.Phone` | `"+994514771559"` | The phone number for the initial admin account. |
| `AUTH_SUPERADMIN_PASSWORD` | `SuperAdmin.Password` | `"zHmdff09!"` | The plain text password for the initial admin account. This will be hashed and stored in the database. |

---

## 🆘 Emergency Access (Break-Glass)

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_EMERGENCY_ACCESS_ENABLED`| `EmergencyAccess.Enabled`| `false` | If `true`, enables access via the `X-Auth-Emergency` header. |
| `AUTH_EMERGENCY_ACCESS_KEY` | `EmergencyAccess.Key` | `null` | The secret key that must be provided in the `X-Auth-Emergency` header. **WARNING: This key grants full SuperAdmin privileges. It must be stored in a secure secret manager (e.g., Azure Key Vault, AWS Secrets Manager) and rotated regularly (every 30-90 days). NEVER commit this key to version control.** |

---

## 🍪 Cookie Configuration

These properties relate to how the Refresh Token is stored in the browser.

| Code Property | Default | Description |
| :--- | :--- | :--- |
| `Cookie.UseCookies` | `true` | If `true`, the package will set an `auth_refresh` cookie on login. |
| `Cookie.CookieName` | `"auth_refresh"` | The name of the refresh token cookie. |
| `Cookie.HttpOnly` | `true` | If `true`, the cookie cannot be accessed by JavaScript (an effective XSS protection). |
| `Cookie.Secure` | `true` | If `true`, the cookie will only be transmitted over HTTPS. |
| `Cookie.SameSite` | `"Strict"` | The SameSite policy for the cookie, which provides CSRF protection. |
