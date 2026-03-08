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
| `AUTH_DB_MIGRATIONS_ASSEMBLY` | — | Custom assembly for EF migrations. |
| `AUTH_ROLE_ALLOW_MULTIPLE` | `false` | Enable support for multiple roles per user. |

## 🛡 Password Policy

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_PASSWORD_MIN_LENGTH` | `8` | Minimum characters required. |
| `AUTH_PASSWORD_REQUIRE_UPPERCASE` | `true` | Require [A-Z]. |
| `AUTH_PASSWORD_REQUIRE_LOWERCASE` | `true` | Require [a-z]. |
| `AUTH_PASSWORD_REQUIRE_DIGIT` | `true` | Require [0-9]. |
| `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` | `false` | Require special characters. |

## 🚀 SuperAdmin Seeding (Startup)

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | `false` | Whether to create the SuperAdmin on startup if missing. |

### 📧 Mailgun & Password Reset
| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_MAILGUN_DOMAIN` | — | Your Mailgun sending domain. |
| `AUTH_MAILGUN_API_KEY` | — | Your Mailgun Private API Key. |
| `AUTH_MAILGUN_FROM` | `noreply@{domain}` | The "From" address for sent emails. |
| `AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES` | `10` | How long a reset OTP remains valid. |

### 🛠 Other Configuration
| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_SUPERADMIN_USERNAME` | — | Root username. |
| `AUTH_SUPERADMIN_EMAIL` | — | Root email. |
| `AUTH_SUPERADMIN_PASSWORD` | — | Root password (autohashed). |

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
| `AUTH_FRONTEND_URL` | `/` | Fallback base URL for OAuth redirects if `returnUrl` is missing or invalid. |
