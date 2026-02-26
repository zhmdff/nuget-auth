# AuthPackage.Seeder — Developer Reference

## Overview

`AuthPackage.Seeder` provides an `IHostedService` that runs at application startup to seed a SuperAdmin user from environment variables. It runs once, checks whether seeding is needed, and exits — it does not block the app or run repeatedly.

---

## How It Works

`SuperAdminSeeder<TUser>` is registered as a `IHostedService`. When the application starts:

1. Reads `AuthPackageOptions.SuperAdmin` from DI
2. Checks `CreateIfNotExists` — if `false`, exits immediately (no-op)
3. Validates required ENV values are present (`Username`/`Email` and `Password`)
4. Calls `IUserRepository.AnyWithRoleAsync("SuperAdmin")` — if any user already has the `SuperAdmin` role, exits immediately (idempotent)
5. Ensures the `SuperAdmin` role record exists in the `Roles` table; creates it if not
6. Hashes the plain password using `IPasswordHasher` (BCrypt PBKDF2 by default)
7. Creates the user record
8. Assigns the `SuperAdmin` role via `IRoleRepository.AssignRoleToUserAsync`
9. Commits everything in a single database transaction
10. Writes an audit log entry (`SuperAdminSeed`, `IsSuccess=true`)
11. Logs success to `ILogger` — **UserId is logged, password is never logged**

---

## Environment Variables

| Variable | Required | Description |
|---|---|---|
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | Yes (to activate) | Set to `true` to enable seeding |
| `AUTH_SUPERADMIN_USERNAME` | At least one of Username/Email | Login username |
| `AUTH_SUPERADMIN_EMAIL` | At least one of Username/Email | Login email |
| `AUTH_SUPERADMIN_PHONE` | No | Optional phone number |
| `AUTH_SUPERADMIN_PASSWORD` | Yes | Plain text password — hashed internally, never logged or persisted as plain text |

---

## Security Rules

**Password handling:**
- The plain password is sourced from `AuthPackageOptions.SuperAdmin.Password` (populated from ENV)
- It is **immediately hashed** using `IPasswordHasher.HashPassword()` before any DB write
- The reference to the plain string is nulled after hashing
- The plain password appears in exactly **zero** log lines, audit records, or error messages
- Because C# strings are interned/GC-managed, full memory clearing is not guaranteed but the reference is eliminated
- After startup, the SuperAdmin password lives only as a BCrypt hash in the database

**Idempotency:**
- Running the seeder multiple starts is safe — it checks the role assignment first
- If `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=false`, the service registers but does nothing
- If the transaction fails, it rolls back entirely — no partial state is committed

**Recommended practice:**
- After first successful seed, set `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=false` in production
- Change the SuperAdmin password through the admin panel after seeding (which will re-hash via `ChangePasswordAsync`)
- Rotate `AUTH_SUPERADMIN_PASSWORD` out of your ENV file immediately after first deployment

---

## The `SuperAdmin` Role

The seeder creates the `SuperAdmin` role with `IsSystem=true`. This flag signals that:
- The role should not be deletable through normal admin UI
- `IPermissionResolver.IsSuperAdmin()` will return `true` for users with this role
- **SuperAdmin bypasses all permission checks** — they can perform every admin operation regardless of what permissions are assigned

The role description is set to:
```
"Full system access. Bypasses all permission checks."
```

---

## Registration

The seeder is registered automatically when `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true`. You do not need to register it manually.

```csharp
// In Program.cs — AddAuthPackage handles this
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
// Seeder registered if AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
```

To register manually (e.g. in tests):

```csharp
builder.Services.AddHostedService<SuperAdminSeeder<ApplicationUser>>();
```

---

## Audit Log Entry

On successful seed:

```json
{
  "actionType": "SuperAdminSeed",
  "isSuccess": true,
  "entityName": "User",
  "entityId": "<superadmin-guid>",
  "userId": "<superadmin-guid>",
  "ipAddress": "SYSTEM",
  "userAgent": "AuthPackage.Seeder",
  "timestamp": "2026-02-26T19:00:00Z"
}
```

On failure (e.g. DB connection issue):

```json
{
  "actionType": "SuperAdminSeed",
  "isSuccess": false,
  "failureReason": "<exception message>",
  "ipAddress": "SYSTEM",
  "userAgent": "AuthPackage.Seeder"
}
```

---

## Example: Minimal ENV Configuration

```env
AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
AUTH_SUPERADMIN_EMAIL=admin@myapp.com
AUTH_SUPERADMIN_PASSWORD=V3ryStr0ng!Pass#2026
```

On startup, the application log will contain:

```
[SuperAdminSeeder] SuperAdmin user created successfully. UserId=xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx
```

And nothing else about the password.

---

## Replacing the Password Hasher

The seeder uses `IPasswordHasher` from DI. If you replace it with Argon2:

```csharp
builder.Services.AddScoped<IPasswordHasher, MyArgon2Hasher>();
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

The seeder will automatically use your hasher for the SuperAdmin password.

---

## Post-Seed Checklist

After the first deployment with seeding enabled:

- [ ] Log in as SuperAdmin to verify credentials
- [ ] Create a real admin account through the admin panel
- [ ] Set `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=false` in production
- [ ] Remove `AUTH_SUPERADMIN_PASSWORD` from production ENV (rotate secrets manager)
- [ ] Change the SuperAdmin password through the app (uses `ChangePasswordAsync`)
