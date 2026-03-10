# Example Backend Implementation Errors & Difficulties

While implementing the `Zhmdff.Auth` package v3.0.0 into the example backend, the following significant difficulties, ambiguities, and bugs were encountered. They should be addressed in future package updates or documentation revisions.

## 1. Ambiguous `ApplicationUser` Class (CS0104)
The `backend` project defined an `ApplicationUser` inheriting from `BaseAuthUser`. However, `Zhmdff.Auth.dll` also contains an exported `ApplicationUser` type (in the `Zhmdff.Auth` namespace). By importing `using Zhmdff.Auth;`, this immediately triggered a **CS0104 Ambiguous Reference** error. 
**Workaround:** Aliased the project's user schema: `using MyUser = Backend.Models.ApplicationUser;`.

## 2. Incorrect Namespace in Documentation (CS0234)
The `usage.md` document step 3 advises using `using Zhmdff.Auth.Infrastructure.Factories;` to inherit `BaseAuthDbContextFactory`. This namespace does not exist (the class is declared directly in `namespace Zhmdff.Auth;`). 
**Workaround:** Removed the incorrect using statement.

## 3. Ambiguous `MapAdminEndpoints` (CS0121)
Calling `app.MapAdminEndpoints()` results in **CS0121 Ambiguous Call** because the extension method is defined in two places simultaneously: `Zhmdff.Auth.AdminEndpoints.MapAdminEndpoints` and `Zhmdff.Auth.AuthExtensions.MapAdminEndpoints`.
**Workaround:** Replaced the line with an explicit path: `Zhmdff.Auth.AdminEndpoints.MapAdminEndpoints(app);`.

## 4. DI Failures when Unloading Services
The prompt dictated turning off services requiring external APIs, so we set `AUTH_PASSWORD_RESET_ENABLED=false` and `AUTH_GOOGLE_ENABLED=false`. Google disables correctly without issue. However, disabling Password Reset bypassed the DI registration for `IPasswordResetOtpRepository` and `IMailSender`.
Because `AuthService<TUser>` takes both `IPasswordResetOtpRepository` and `IMailSender` structurally in its constructor without `?` optional wrappers, the ASP.NET Core DI Container failed with "Unable to resolve service" on startup.
**Workaround:** In `Program.cs`, we were forced to write manual, stubbed registrations:
```csharp
builder.Services.AddScoped<IPasswordResetOtpRepository, PasswordResetOtpRepository<MyUser>>();
builder.Services.AddScoped<IMailSender, DummyMailSender>();
```

## 5. EF Core Ambiguous DbContext Resolution
When EF Core design-time CLI scans the assemblies for `DbContext`s, it inspects the `Zhmdff.Auth.dll` and finds *two* variations of DbContext:
- `Zhmdff.Auth.AuthDbContext<Backend.Models.ApplicationUser>`
- `Zhmdff.Auth.AuthDbContext<Zhmdff.Auth.ApplicationUser>`

This crashed the EF toolchain entirely (`More than one DbContext was found. Specify which one to use.`). Furthermore, applying the `--context` argument with the fully-qualified generic assembly string would falsely succeed reading "No migrations were applied. The database is already up to date" while generating a completely blank SQL schema script.

**Workaround:** We had to abandon `BaseAuthDbContextFactory` entirely. Instead, we were forced to define a concrete, non-generic inheritance class inside the backend project (`public class AppDbContext : AuthDbContext<MyUser>`), map `AddDbContext` in `Program.cs` manually, and pass `--context AppDbContext` to the `dotnet ef` tools so it correctly scoped the assembly schema.