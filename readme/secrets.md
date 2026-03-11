# Zhmdff.Auth Environment Secrets

The package is configured primarily via environment variables. These can be set in a `.env` file, `appsettings.json`, or directly in the OS environment.

## 🔑 Mandatory Configuration

| Variable | Description | Requirement |
| :--- | :--- | :--- |
| `AUTH_JWT_SECRET` | The signing key for the JWT (minimum 32 characters). | **Critical** |
| `AUTH_JWT_ISSUER` | A string representing the token issuer (e.g., your company name). | **Required** |
| `AUTH_JWT_AUDIENCE` | A string representing the token audience (e.g., your application name). | **Required** |
| `AUTH_DB_PROVIDER` | The database provider. Can be `postgres` or `mssql`. | **Required** |
| `AUTH_DB_CONNECTION_STRING`| The full connection string to your database. | **Required** |
| `AUTH_ENV_SECRET` | A secret used to verify the integrity of the environment. | **Required** |

## ⚙️ Security & Identity

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_PROJECT_ID` | — | An identifier for multi-project isolation. |
| `AUTH_JWT_EXP_MINUTES` | `60` | The lifetime of the access token in minutes. |
| `AUTH_REFRESH_TOKEN_EXP_DAYS` | `7` | The lifetime of the refresh token in days. |
| `AUTH_REGISTER_ALLOW_ANONYMOUS`| `true` | If `true`, allows anonymous registration. |
| `AUTH_ROLE_ALLOW_MULTIPLE` | `false` | If `true`, enables support for multiple roles per user. |

## 🛡 Password Policy

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_PASSWORD_MIN_LENGTH` | `8` | The minimum number of characters required. |
| `AUTH_PASSWORD_REQUIRE_UPPERCASE` | `true` | If `true`, requires at least one uppercase letter. |
| `AUTH_PASSWORD_REQUIRE_LOWERCASE` | `true` | If `true`, requires at least one lowercase letter. |
| `AUTH_PASSWORD_REQUIRE_DIGIT` | `true` | If `true`, requires at least one number. |
| `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` | `false` | If `true`, requires at least one special character. |

## 📧 Password Reset & Email

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_PASSWORD_RESET_ENABLED` | `true` | If `true`, enables the forgot/reset password feature. |
| `AUTH_MAIL_PROVIDER` | `mailgun` | The mail service to use. Can be `mailgun` or `brevo`. |
| `AUTH_MAILGUN_DOMAIN` | — | Your sending domain for Mailgun. |
| `AUTH_MAILGUN_API_KEY` | — | Your Private API Key for Mailgun. |
| `AUTH_MAILGUN_FROM` | — | The "From" email address to use for sending emails. |
| `AUTH_BREVO_API_KEY` | — | Your API Key for Brevo. |
| `AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES` | `15` | The duration of the OTP validity in minutes. |

## 🚀 SuperAdmin Seeding

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | `true` | If `true`, creates the SuperAdmin on startup if it is missing. |
| `AUTH_SUPERADMIN_USERNAME` | `"zhmdff"` | The username for the root user. |
| `AUTH_SUPERADMIN_EMAIL` | `"zhmdff@gmail.com"` | The email for the root user. |
| `AUTH_SUPERADMIN_PASSWORD` | `"zHmdff09!"` | The plain text password for the root user. |

## 🆘 Emergency Access (Break-Glass)

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_EMERGENCY_ACCESS_ENABLED` | `false` | If `true`, enables the emergency access bypass header. |
| `AUTH_EMERGENCY_ACCESS_KEY` | — | Secret key for `X-Auth-Emergency` header. **WARNING: This key grants full SuperAdmin privileges. It must be stored in a secure secret manager (e.g., Azure Key Vault, AWS Secrets Manager) and rotated regularly (every 30-90 days). NEVER commit this key to version control.** |

## 🌐 Google OAuth & Frontend Routing

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_GOOGLE_ENABLED` | `false` | If `true`, enables Google Social Login. |
| `AUTH_GOOGLE_CLIENT_ID` | — | Your Google Client ID. |
| `AUTH_GOOGLE_CLIENT_SECRET` | — | Your Google Client Secret. |
| `AUTH_FRONTEND_URL` | — | The base URL for your frontend application. |

## ⚡ Performance & Rate Limiting

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_RATELIMIT_ENABLED` | `true` | If `true`, enables rate limiting on the authentication endpoints. |
| `AUTH_RATELIMIT_PERMIT_LIMIT` | `10` | The number of permits per window. |
| `AUTH_RATELIMIT_WINDOW_SECONDS` | `60` | The size of the window in seconds. |

## 🛡 Security Headers

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_SECURITY_HEADERS_ENABLED` | `true` | If `true`, enables standard security headers. |
| `AUTH_SECURITY_HEADERS_CSP` | — | A custom Content Security Policy. |

## 🌎 CORS Settings

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_CORS_ALLOWED_ORIGINS`| `AUTH_FRONTEND_URL`| A comma-separated list of allowed origins. |
| `AUTH_CORS_ALLOW_ANY_ORIGIN`| `false` | If `true`, enables `AllowAnyOrigin`. This is **DANGEROUS** for production. |
