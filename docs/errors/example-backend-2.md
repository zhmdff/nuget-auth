# Zhmdff.Auth Implementation Errors & Difficulties (v3)

## 1. Ambiguous Reference: `ApplicationUser`
- **Problem**: When a project defines its own `ApplicationUser` and also imports `Zhmdff.Auth`, the compiler cannot determine which one to use when referring to `ApplicationUser` without a namespace.
- **Error**: `error CS0104: 'ApplicationUser' is an ambiguous reference between 'backend.Models.ApplicationUser' and 'Zhmdff.Auth.ApplicationUser'`
- **Fix**: Use fully qualified names or an alias. For example, in `AppDbContext.cs`:
  ```csharp
  public class AppDbContext : AuthDbContext<backend.Models.ApplicationUser>
  {
      public AppDbContext(DbContextOptions<AuthDbContext<backend.Models.ApplicationUser>> options) : base(options) { }
  }
  ```

## 2. Method Overload: `MapAdminEndpoints`
- **Problem**: Some versions or environments might fail to resolve the parameterless `MapAdminEndpoints()` extension method, leading to an argument mismatch error.
- **Error**: `error CS1501: No overload for method 'MapAdminEndpoints' takes 0 arguments`
- **Fix**: Call the method explicitly using its static class or ensure the correct namespace is imported. If extension method resolution fails, try:
  ```csharp
  Zhmdff.Auth.AdminEndpoints.MapAdminEndpoints(app);
  ```

## 3. Missing Design Package: `Microsoft.EntityFrameworkCore.Design`
- **Problem**: Generating migrations requires the EF Core Design tools package to be installed in the startup project.
- **Error**: `Your startup project 'backend' doesn't reference Microsoft.EntityFrameworkCore.Design.`
- **Fix**: Install the package via CLI:
  ```bash
  dotnet add package Microsoft.EntityFrameworkCore.Design --version 8.0.0
  ```

## 4. Design-Time DbContext Creation
- **Problem**: The EF Core tools may fail to create the `DbContext` if the application host cannot be built due to startup exceptions (e.g., missing configuration or middleware order issues).
- **Error**: `Unable to create a 'DbContext' of type 'AppDbContext'.`
- **Fix**: Ensure `appsettings.json` is correctly structured and all required `AUTH_*` variables are present. Verify that `Program.cs` doesn't throw exceptions during `builder.Build()`.

## 5. Assembly Loading: `Microsoft.Extensions.*` and `Microsoft.EntityFrameworkCore`
- **Problem**: In some environments, the runtime may fail to find specific versions of abstractions or EF Core packages required by the package (e.g., version mismatch between 8.0.0 and 8.0.12).
- **Error**: `System.IO.FileNotFoundException: Could not load file or assembly 'Microsoft.EntityFrameworkCore, Version=8.0.12.0...'`
- **Fix**: Run `dotnet restore` on the project. If the issue persists, explicitly add the matching versions to the startup project:
  ```bash
  dotnet add package Microsoft.EntityFrameworkCore --version 8.0.12
  dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.12
  dotnet add package Microsoft.EntityFrameworkCore.Design --version 8.0.12
  dotnet add package Microsoft.Extensions.Configuration.Abstractions --version 8.0.0
  ```
