# zhmdff Authentication (AuthPackage)

A powerful, production-ready, modular authentication library for ASP.NET Core.

## 📁 Project Structure

This repository is organized into a clean modular architecture:

- **`src/AuthPackage.Core`**: Core entities, interfaces, and options.
- **`src/AuthPackage.Infrastructure`**: EF Core repositories, DB context, and default strategy implementations (BCrypt, SHA256).
- **`src/AuthPackage.Web`**: Web extensions, DI registration, and Minimal API endpoint mapping.

## 🚀 Getting Started

The easiest way to use this library is to install the consolidated package:

```bash
dotnet add package zhmdff.Auth
```

### Quick Integration

1. **Add Services**:

   ```csharp
   builder.Services.AddAuthPackage<ApplicationUser>(options => {
       options.Jwt.SecretKey = "your-secret-key";
       // ... other options
   });
   ```

2. **Map Endpoints**:
   ```csharp
   app.MapAuthEndpoints<ApplicationUser>();
   ```

## 📖 Documentation

- [Core Documentation](src/AuthPackage.Core/README.md)
- [Infrastructure Documentation](src/AuthPackage.Infrastructure/README.md)
- [Web/Package Documentation](src/AuthPackage.Web/README.md)
- [Full Usage Guide](src/AuthPackage.Web/USAGE.md)

## 📄 License

MIT
