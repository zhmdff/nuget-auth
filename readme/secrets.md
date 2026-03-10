# Zhmdff.Auth Environment Secrets

The package is configured primarily via environment variables. These can be set in a `.env` file, `appsettings.json`, or directly in the OS environment.

## 🔑 Mandatory Configuration

| Variable | Description | Requirement |
| :--- | :--- | :--- |
| `AUTH_JWT_SECRET` | Signing key for JWT (min 32 chars). | **Critical** |
| `AUTH_JWT_ISSUER` | String representing the token issuer. | **Required** |
| `AUTH_JWT_AUDIENCE` | String representing the token audience. | **Required** |
| `AUTH_DB_PROVIDER` | `postgres` or `mssql`. | **Required** |
| `AUTH_DB_CONNECTION_STRING`| Database connection string. | **Required** |
| `AUTH_ENV_SECRET` | Secret to verify environment integrity. | **Required** |

## ⚙️ Security & Identity

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_PROJECT_ID` | — | Multi-project isolation identifier. |
| `AUTH_JWT_EXP_MINUTES` | `60` | Access token lifetime. |
| `AUTH_REFRESH_TOKEN_EXP_DAYS` | `7` | Refresh token lifetime. |
| `AUTH_REGISTER_ALLOW_ANONYMOUS`| `true` | Allow anonymous registration. |
| `AUTH_ROLE_ALLOW_MULTIPLE` | `false` | Enable support for multiple roles per user. |

## 🛡 Password Policy

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_PASSWORD_MIN_LENGTH` | `8` | Minimum characters required. |
| `AUTH_PASSWORD_REQUIRE_UPPERCASE` | `true` | Require [A-Z]. |
| `AUTH_PASSWORD_REQUIRE_LOWERCASE` | `true` | Require [a-z]. |
| `AUTH_PASSWORD_REQUIRE_DIGIT` | `true` | Require [0-9]. |
| `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` | `false` | Require special characters. |

## 📧 Password Reset & Email

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_PASSWORD_RESET_ENABLED` | `true` | Enable forgot/reset password feature. |
| `AUTH_MAIL_PROVIDER` | `mailgun` | Mail service: `mailgun` or `brevo`. |
| `AUTH_MAILGUN_DOMAIN` | — | Your Mailgun sending domain. |
| `AUTH_MAILGUN_API_KEY` | — | Your Mailgun Private API Key. |
| `AUTH_MAILGUN_FROM` | — | The "From" email address. |
| `AUTH_BREVO_API_KEY` | — | Your Brevo API Key. |
| `AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES` | `15` | OTP validity duration. |

## 🚀 SuperAdmin Seeding

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | `true` | Create SuperAdmin on startup if missing. |
| `AUTH_SUPERADMIN_USERNAME` | `"zhmdff"` | Root username. |
| `AUTH_SUPERADMIN_EMAIL` | `"zhmdff@gmail.com"` | Root email. |
| `AUTH_SUPERADMIN_PASSWORD` | `"zHmdff09!"` | Root password. |

## 🆘 Emergency Access (Break-Glass)

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_EMERGENCY_ACCESS_ENABLED` | `false` | Enable bypass header. |
| `AUTH_EMERGENCY_ACCESS_KEY` | — | Secret key for `X-Auth-Emergency` header. |

## 🌐 Google OAuth & Frontend Routing

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_GOOGLE_ENABLED` | `false` | Enable Google Social Login. |
| `AUTH_GOOGLE_CLIENT_ID` | — | Google Client ID. |
| `AUTH_GOOGLE_CLIENT_SECRET` | — | Google Client Secret. |
| `AUTH_FRONTEND_URL` | — | Base URL for frontend application. |

## ⚡ Performance & Rate Limiting

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_RATELIMIT_ENABLED` | `true` | Enable rate limiting on auth endpoints. |
| `AUTH_RATELIMIT_PERMIT_LIMIT` | `10` | Permits per window. |
| `AUTH_RATELIMIT_WINDOW_SECONDS` | `60` | Window size in seconds. |

## 🛡 Security Headers

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_SECURITY_HEADERS_ENABLED` | `true` | Enable standard security headers. |
| `AUTH_SECURITY_HEADERS_CSP` | — | Custom Content Security Policy. |

## 🌎 CORS Settings

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_CORS_ALLOWED_ORIGINS`| `AUTH_FRONTEND_URL`| Comma-separated list of allowed origins. |
| `AUTH_CORS_ALLOW_ANY_ORIGIN`| `false` | Enable `AllowAnyOrigin` (DANGEROUS). |
