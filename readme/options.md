# Zhmdff.Auth Configuration Options

**Zhmdff.Auth** uses an Environment-First configuration model. You can configure the package using:
1. **Environment Variables** (OS-level or via `.env` file).
2. **`IConfiguration`** providers (e.g., `appsettings.json`).
3. **Fluent API** overrides during `AddAuthPackage` registration.

---

## 🔑 Core Settings

These settings are essential for the overall behavior of the package.

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_PROJECT_ID` | `ProjectId` | `""` | Unique identifier for your project. Included in JWT claims to isolate sessions. |
| `AUTH_ENV_SECRET` | `EnvSecret` | `""` | A secret string used to verify the integrity of the environment configuration. |
| `AUTH_FRONTEND_URL` | `FrontendUrl` | `""` | The base URL of your frontend application. Used for OAuth redirects and email links. |

---

## 🛡 Authentication & JWT

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_JWT_SECRET` | `Jwt.SecretKey` | `""` | **[CRITICAL]** The 32+ character signing key for your HS256 JWTs. |
| `AUTH_JWT_ISSUER` | `Jwt.Issuer` | `""` | The issuer claim `iss` added to tokens. |
| `AUTH_JWT_AUDIENCE` | `Jwt.Audience` | `""` | The audience claim `aud` added to tokens. |
| `AUTH_JWT_EXP_MINUTES` | `Jwt.ExpiryMinutes`| `60` | Lifespan of the Access Token in minutes. |
| `AUTH_REFRESH_TOKEN_EXP_DAYS`| `RefreshToken.ExpiryDays`| `7` | Lifespan of the Refresh Token in days. |

---

## 🗄 Database Configuration

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_DB_PROVIDER` | `Database.Provider` | `"mssql"` | `postgres` or `mssql`. Determines the EF Core driver used. |
| `AUTH_DB_CONNECTION_STRING`| `Database.ConnectionString`| `""` | The connection string for your database. |
| `AUTH_DB_MIGRATIONS_ASSEMBLY`| `Database.MigrationsAssembly`| `null` | The name of the assembly containing your EF migrations. |

---

## 📝 Registration Policy

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_REGISTER_ALLOW_ANONYMOUS`| `Register.AllowAnonymous`| `true` | If `true`, anybody can register. If `false`, only SuperAdmins can create users. |

---

## 🔒 Password Policy

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_PASSWORD_MIN_LENGTH` | `Password.MinLength` | `8` | Minimum number of characters required. |
| `AUTH_PASSWORD_REQUIRE_UPPERCASE`| `Password.RequireUppercase`| `true` | Requires at least one [A-Z]. |
| `AUTH_PASSWORD_REQUIRE_LOWERCASE`| `Password.RequireLowercase`| `true` | Requires at least one [a-z]. |
| `AUTH_PASSWORD_REQUIRE_DIGIT` | `Password.RequireDigit` | `true` | Requires at least one [0-9]. |
| `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR`| `Password.RequireSpecialChar`| `false` | Requires at least one special character. |
| `AUTH_BCRYPT_WORK_FACTOR` | `Password.BcryptWorkFactor`| `11` | The work factor (cost) for BCrypt hashing. |

---

## 🚫 Account Lockout

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_LOCKOUT_MAX_ATTEMPTS` | `Lockout.MaxFailedAttempts`| `5` | Maximum failed logins before account is locked. |
| `AUTH_LOCKOUT_MINUTES` | `Lockout.LockoutMinutes`| `15` | Duration of the account lockout in minutes. |

---

## 🎭 Role Options

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_ROLE_ALLOW_MULTIPLE`| `Role.AllowMultipleRoles`| `false` | If `false`, users can only have one role. Assigning a new one replaces the old. |

---

## 📧 Password Reset & Email

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_PASSWORD_RESET_ENABLED` | `PasswordReset.Enabled` | `true` | Master toggle for the forgot/reset password flow. |
| `AUTH_MAIL_PROVIDER` | `PasswordReset.MailProvider`| `"mailgun"`| `mailgun` or `brevo`. |
| `AUTH_BREVO_API_KEY` | `PasswordReset.BrevoApiKey` | `""` | Your Brevo API Key. |
| `AUTH_MAILGUN_DOMAIN` | `PasswordReset.MailgunDomain`| `""` | Your Mailgun sending domain. |
| `AUTH_MAILGUN_API_KEY` | `PasswordReset.MailgunApiKey`| `""` | Your Mailgun Private API Key. |
| `AUTH_MAILGUN_FROM` | `PasswordReset.FromAddress` | `null` | The "From" display name and email. Defaults to noreply@domain. |
| `AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES`| `PasswordReset.OtpExpiryMinutes`| `10` | OTP validity window. |

---

## 🌐 Google Social Login

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_GOOGLE_ENABLED` | `Google.Enabled` | `false` | Enable/Disable Google OAuth scheme. |
| `AUTH_GOOGLE_CLIENT_ID` | `Google.ClientId` | `""` | Google Cloud Console Client ID. |
| `AUTH_GOOGLE_CLIENT_SECRET` | `Google.ClientSecret` | `""` | Google Cloud Console Client Secret. |

---

## ⚡ Rate Limiting

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_RATELIMIT_ENABLED` | `RateLimit.EnableRateLimiting`| `true` | Enable brute-force protection middleware. |
| `AUTH_RATELIMIT_PERMIT_LIMIT` | `RateLimit.PermitLimit` | `10` | Requests allowed per window. |
| `AUTH_RATELIMIT_WINDOW_SECONDS`| `RateLimit.WindowSeconds`| `60` | Period in seconds for the request limit. |
| `AUTH_RATELIMIT_QUEUE_LIMIT` | `RateLimit.QueueLimit` | `0` | Number of requests to queue when limit is hit. |

---

## 🌎 CORS Configuration

The package automatically configures a CORS policy named `"ZhmdffAuthCors"`.

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_CORS_ALLOWED_ORIGINS` | `Cors.AllowedOrigins` | `FrontendUrl`| Comma-separated list of allowed origins. |
| `AUTH_CORS_ALLOW_ANY_ORIGIN`| `Cors.AllowAnyOrigin` | `false` | If `true`, allows any origin (DANGEROUS for production). |

---

## 🛡 Security Headers

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_SECURITY_HEADERS_ENABLED`| `SecurityHeaders.Enable` | `true` | Inject HSTS, X-Frame-Options, CSP, etc. |
| `AUTH_SECURITY_HEADERS_CSP` | `SecurityHeaders.ContentSecurityPolicy`| `"default-src 'self'"`| Custom CSP string. |

---

## 🚀 SuperAdmin Seeding

Used for initial deployment to guarantee access.

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS`| `SuperAdmin.CreateIfNotExists`| `true` | Check DB on startup and create admin if missing. |
| `AUTH_SUPERADMIN_USERNAME`| `SuperAdmin.Username` | `"zhmdff"` | Initial admin username. |
| `AUTH_SUPERADMIN_EMAIL` | `SuperAdmin.Email` | `"zhmdff@gmail.com"` | Initial admin email. |
| `AUTH_SUPERADMIN_PHONE` | `SuperAdmin.Phone` | `"+994514771559"` | Initial admin phone. |
| `AUTH_SUPERADMIN_PASSWORD` | `SuperAdmin.Password` | `"zHmdff09!"` | Initial admin password (plain text, hashed in DB). |

---

## 🆘 Emergency Access (Break-Glass)

| Environment Variable | Code Property | Default | Description |
| :--- | :--- | :--- | :--- |
| `AUTH_EMERGENCY_ACCESS_ENABLED`| `EmergencyAccess.Enabled`| `false` | Enable access via `X-Auth-Emergency` header. |
| `AUTH_EMERGENCY_ACCESS_KEY` | `EmergencyAccess.Key` | `null` | Secret key for the emergency header. |

---

## 🍪 Cookie Configuration

These properties relate to how the Refresh Token is stored in the browser.

| Code Property | Default | Description |
| :--- | :--- | :--- |
| `Cookie.UseCookies` | `true` | If true, sets `auth_refresh` cookie on login. |
| `Cookie.CookieName` | `"auth_refresh"` | The name of the refresh token cookie. |
| `Cookie.HttpOnly` | `true` | Prevents JavaScript from accessing the cookie (XSS protection). |
| `Cookie.Secure` | `true` | Transmits cookie only over HTTPS. |
| `Cookie.SameSite` | `"Strict"` | CSRF protection policy. |
