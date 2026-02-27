# AuthPackage.Seeder — Implementation Reference

## ⚙️ Configuration Variables

The Seeder is entirely driven by environment variables. Ensure these are set in your production or staging environment.

| Variable | Requirement | Description |
| :--- | :--- | :--- |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | Optional | Set to `true` to enable the seeder logic. |
| `AUTH_SUPERADMIN_USERNAME` | Conditional | The initial username. Required if email is not set. |
| `AUTH_SUPERADMIN_EMAIL` | Conditional | The initial email. Required if username is not set. |
| `AUTH_SUPERADMIN_PASSWORD` | Mandatory | The plain password to be hashed. |
| `AUTH_SUPERADMIN_PHONE` | Optional | Initial phone number for the SuperAdmin. |

---

## 🔄 Execution Flow

1.  **Startup**: When the host starts, the `SuperAdminSeeder` resolves the DB context and repositories.
2.  **Validation**: It checks if `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` is `true`.
3.  **Existence Check**: It queries the database for any user with the `SuperAdmin` role. If one exists, the seeder **exits silently**.
4.  **Transaction**: If no admin exists:
    *   Creates the `SuperAdmin` role if missing.
    *   Hashes the ENV password.
    *   Creates the user.
    *   Assigns the role.
    *   Writes an Audit Log.
5.  **Completion**: Logs a "SuperAdmin user created" info message with the User ID.

---

## 🛡 Security Recommendations

> [!CAUTION]
> Never leave the `AUTH_SUPERADMIN_PASSWORD` in your production environment long-term.

1.  **Seed Once**: Use the seeder for the first deployment.
2.  **Rotate**: Log in, create your real organizational admin accounts, and then remove the Seeder environment variables.
3.  **Deactivate**: Set `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=false` after initial setup to minimize attack surface.

---

## 💡 Troubleshooting

*   **Seeder skipped**: If the logs say "SuperAdmin user already exists", the system found a user with the `SuperAdmin` role in the `Roles` table or mapped to a user.
*   **Password Missing**: If `AUTH_SUPERADMIN_PASSWORD` is blank, the seeder will log an error and abort to prevent creating an account with a blank password.
