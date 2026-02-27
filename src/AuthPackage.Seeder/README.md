# Zhmdff.Auth.Seeder — System Bootstrapping

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth.Seeder-blue)](https://www.nuget.org/packages/Zhmdff.Auth)

`AuthPackage.Seeder` is a critical utility for initial system setups. It provides an automated, idempotent way to bootstrap a `SuperAdmin` user using only environment variables.

---

## 🏛 Responsibilities

*   **Role Discovery**: Ensuring the `SuperAdmin` role exists in the database.
*   **Idempotent Seeding**: Checking for existing admins before creating a new one.
*   **Secure Hashing**: Using the system's `IPasswordHasher` to securely store the initial password from ENV.
*   **Zero-UI Setup**: Enabling system access immediately after a new deployment without requiring manual DB entries.

---

## 🛡 Security First

The Seeder is designed with "Security by Default" principles:
1.  **Plain Text Exposure**: The seeder reads the password from memory/ENV, hashes it immediately, and nulls the reference to the plain string as soon as the hash is generated.
2.  **Audit Logs**: Every successful or failed seed attempt is logged as a `SuperAdminSeed` event.
3.  **Password Privacy**: Initial passwords are never logged or echoed to console outputs.

---

## 🚀 Activation

The seeder runs as an `IHostedService` and is activated conditionally based on your environment configuration.

```env
AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
AUTH_SUPERADMIN_USERNAME=admin
AUTH_SUPERADMIN_PASSWORD=V3ryStr0ngP@ssw0rd!
```

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
