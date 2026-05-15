# 📖 Zhmdff.Auth — Detailed Usage Guide

> [!WARNING]
> **Known Issues:**
> - **OAuth Linking**: Issues reported with state management and concurrency during account linking.
> - **Brevo Mail Sender**: Integration is currently not working properly.

This guide provides step-by-step instructions and code examples for implementing the `Zhmdff.Auth` package in real-world applications, based on the patterns used in the `auth-test` reference project.

---

## 🏗 Backend Implementation (ASP.NET Core)

### 1. Define Your User Model
Inherit from `BaseAuthUser` to leverage core identity properties (Email, Username, MFA status, etc.).

```csharp
using Zhmdff.Auth;

public class ApplicationUser : BaseAuthUser 
{
    // Add custom properties here if needed
    // public string? CompanyName { get; set; }
}
```

### 2. Configure Database Context
Inherit from `AuthDbContext<TUser>` to include all necessary auth tables (Users, Roles, Permissions, AuditLogs, etc.).

```csharp
using Zhmdff.Auth;
using Microsoft.EntityFrameworkCore;

public class AppDbContext : AuthDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
}
```

### 3. Initialize Services (Program.cs)
Register the package and map the required middleware and endpoints.

```csharp
using Zhmdff.Auth;

var builder = WebApplication.CreateBuilder(args);

// Register AuthPackage with your User and DbContext types
builder.Services.AddAuthPackage<ApplicationUser, AppDbContext>(builder.Configuration);

var app = builder.Build();

// Essential Middleware Order
app.UseAuthPackage<ApplicationUser>(); // Injects security headers and CORS
app.UseAuthentication();
app.UseAuthorization();

// Map Minimal API Endpoints
app.MapAuthEndpoints<ApplicationUser>();   // /auth/*
app.MapAdminEndpoints<ApplicationUser>();  // /admin/*

app.Run();
```

---

## ⚙️ Core Configuration (appsettings.json)

The package requires specific configuration to function. Below is a production-ready template.

```json
{
  "Auth": {
    "ProjectId": "MY_UNIQUE_APP_ID",
    "EnvSecret": "SUPER_SECRET_ENV_KEY",
    "Jwt": {
      "SecretKey": "YOUR_LONG_RANDOM_SECRET_KEY_HERE",
      "Issuer": "https://api.myapp.com",
      "Audience": "https://myapp.com"
    },
    "Database": {
      "Provider": "mssql",
      "ConnectionString": "Server=...;Database=...;User Id=...;Password=...;"
    },
    "SuperAdmin": {
      "Username": "admin",
      "Email": "admin@myapp.com",
      "Password": "InitialSecurePassword123!",
      "CreateIfNotExists": true,
      "SeedPreset": "Full"
    },
    "Cookie": {
      "UseCookies": true,
      "CookieName": "auth_refresh",
      "Secure": true,
      "SameSite": "Lax"
    }
  }
}
```

---

## 🌐 Frontend Integration (Next.js)

### 1. Global Auth Provider
Wrap your application in the `AuthProvider` to enable global state management and automatic token handling.

```tsx
// app/AuthWrapper.tsx
"use client";
import { AuthProvider } from "@zhmdff/auth-react";

export function AuthWrapper({ children }: { children: React.ReactNode }) {
  return (
    <AuthProvider
      authUrl="https://api.myapp.com/auth"
      apiUrl="https://api.myapp.com"
    >
      {children}
    </AuthProvider>
  );
}
```

### 2. Implementing Login with MFA
The `useAuth` hook manages the complex flow of checking for required 2FA codes.

```tsx
const { login, verifyMfa } = useAuth();

// Standard Login
const res = await login({ Identifier: email, Password: password });

if (res.Success && res.RequiresTwoFactor) {
    // Show MFA input field
    setRequiresMfa(true);
}

// Verify MFA Code
const mfaRes = await verifyMfa({ UserId: userId, Code: code });
if (mfaRes.Success) {
    router.push("/dashboard");
}
```

### 3. Social Authentication
Use the pre-built login buttons. The package handles the OAuth redirect and callback logic automatically.

```tsx
import { 
  GoogleLoginButton, 
  GitHubLoginButton, 
  FacebookLoginButton, 
  AppleLoginButton 
} from "@zhmdff/auth-react";

export function SocialLogins() {
    return (
        <div className="grid gap-4">
            <GoogleLoginButton />
            <GitHubLoginButton />
        </div>
    );
}
```

---

## 🛠 Advanced Scenarios

### 1. Role-Based Access Control (RBAC)
Protect routes or components based on user permissions or roles.

```csharp
// Backend: Policy protection
app.MapGet("/secure-data", () => "Secret")
   .RequireAuthorization("AdminOnly");
```

```tsx
// Frontend: Conditional rendering
const { User } = useAuth();
if (User?.Roles?.includes("Admin")) {
    return <AdminPanel />;
}
```

### 2. Customizing Registration Policy
If you need to validate users against external systems during registration, override the `IRegistrationPolicy`.

```csharp
public class CustomRegistrationPolicy : IRegistrationPolicy<ApplicationUser>
{
    public async Task<Result> ValidateAsync(RegisterRequest req)
    {
        if (!req.Email.EndsWith("@company.com"))
            return Result.Failure("Only company emails allowed.");
        return Result.Succeeded();
    }
}

// In Program.cs
builder.Services.AddScoped<IRegistrationPolicy<ApplicationUser>, CustomRegistrationPolicy>();
```

### 3. Emergency Access (Break-Glass)
Enable emergency login via configuration. This is used when external identity providers are down.

1. Set `Auth:EmergencyAccess:Enabled` to `true`.
2. Generate an `AUTH_EMERGENCY_ACCESS_KEY`.
3. Use the `/auth/emergency` endpoint with the key from an allowed IP.

---

## ⚠️ Security Checklist
- [ ] **JWT Secret**: Use a key at least 256 bits long.
- [ ] **HTTPS**: Ensure `Auth:Cookie:Secure` is true.
- [ ] **Database**: Use `EnsureCreated()` or Migrations on startup only for testing environments. Use `ApplyMigrations()` in production.
- [ ] **CORS**: Strictly define `Auth:Cors:AllowedOrigins` to prevent unauthorized cross-origin requests.
