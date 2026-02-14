# AuthPackage Usage Example

This example demonstrates how to use the AuthPackage in a real ASP.NET Core application.

## Project Structure

```
ExampleApp/
├── Controllers/
│   └── UserAuthController.cs
├── Data/
│   └── ApplicationDbContext.cs
├── Repositories/
│   ├── UserRepository.cs
│   ├── RefreshTokenRepository.cs
│   └── AuditLogRepository.cs
├── Program.cs
└── appsettings.json
```

## Step-by-Step Setup

### 1. Create New Project

```powershell
dotnet new webapi -n ExampleApp
cd ExampleApp
```

### 2. Install Packages

```powershell
# Install AuthPackage (from local source or private NuGet)
dotnet add package MyCompany.AuthPackage --source "C:\Projects\AuthPackage\bin\Release"

# Install Entity Framework
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Tools
```

### 3. Configure appsettings.json

```json
{
  "AuthPackage": {
    "JwtSettings": {
      "Secret": "your-super-secret-key-at-least-32-characters-long-for-security",
      "Issuer": "ExampleApp",
      "Audience": "ExampleAppFrontend",
      "AccessTokenExpirationMinutes": 15,
      "RefreshTokenExpirationDays": 7
    },
    "SecuritySettings": {
      "MaxFailedLoginAttempts": 5,
      "LockoutDurationMinutes": 15,
      "EnableAuditLogging": true,
      "EnableSecurityAlerts": true,
      "EnableTokenFamilyTracking": true
    },
    "CookieSettings": {
      "CookieName": "refreshToken",
      "HttpOnly": true,
      "Secure": true,
      "SameSite": "None",
      "Path": "/api",
      "IsEssential": true
    }
  },
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=ExampleAppDb;Trusted_Connection=True;Encrypt=False"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

### 4. Create ApplicationDbContext.cs

See the main README.md for the complete implementation.

### 5. Create Repositories

See the main README.md for UserRepository, RefreshTokenRepository, and AuditLogRepository implementations.

### 6. Configure Program.cs

```csharp
using AuthPackage.Entities;
using AuthPackage.Extensions;
using AuthPackage.Interfaces;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Register repositories
builder.Services.AddScoped<IUserRepository<User>, UserRepository>();
builder.Services.AddScoped<IRefreshTokenRepository<User>, RefreshTokenRepository>();
builder.Services.AddScoped<IAuditLogRepository, AuditLogRepository>();

// Add AuthPackage with all features
builder.Services.AddAuthPackage<User>(builder.Configuration);
builder.Services.AddTokenCleanupService<User>();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:3000", "http://localhost:5173")
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

var app = builder.Build();

// Configure pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");
app.UseHttpsRedirection();

// Use AuthPackage middleware (includes authentication, authorization, exception handling, and logging)
app.UseAuthPackage();

app.MapControllers();

app.Run();
```

### 7. Create UserAuthController.cs

```csharp
using AuthPackage.Controllers;
using AuthPackage.Entities;
using AuthPackage.Interfaces;
using AuthPackage.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ExampleApp.Controllers
{
    [Route("api/auth")]
    public class UserAuthController : AuthController<User>
    {
        public UserAuthController(
            IAuthService<User> authService, 
            IOptions<AuthPackageOptions> options) 
            : base(authService, options)
        {
        }

        // All authentication endpoints are inherited:
        // POST /api/auth/register
        // POST /api/auth/login
        // POST /api/auth/refresh
        // POST /api/auth/logout
        // POST /api/auth/forgot-password
        // POST /api/auth/reset-password
        // POST /api/auth/change-password
    }
}
```

### 8. Run Migrations

```powershell
dotnet ef migrations add InitialCreate
dotnet ef database update
```

### 9. Run the Application

```powershell
dotnet run
```

## Testing with Swagger

1. Navigate to `https://localhost:5001/swagger`
2. Test the `/api/auth/register` endpoint:
   ```json
   {
     "identifier": "user@example.com",
     "password": "SecurePassword123!",
     "fullName": "John Doe"
   }
   ```
3. Test the `/api/auth/login` endpoint with the same credentials
4. Use the returned `accessToken` for authenticated requests

## Frontend Integration Example (React)

```typescript
// authService.ts
const API_URL = 'https://localhost:5001/api/auth';

export const authService = {
  async register(email: string, password: string, fullName: string) {
    const response = await fetch(`${API_URL}/register`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      credentials: 'include',
      body: JSON.stringify({ 
        identifier: email, 
        password, 
        fullName 
      })
    });
    
    if (!response.ok) {
      const error = await response.json();
      throw new Error(error.message);
    }
    
    const data = await response.json();
    localStorage.setItem('accessToken', data.accessToken);
    return data;
  },

  async login(identifier: string, password: string) {
    const response = await fetch(`${API_URL}/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      credentials: 'include',
      body: JSON.stringify({ identifier, password })
    });
    
    if (!response.ok) {
      const error = await response.json();
      throw new Error(error.message);
    }
    
    const data = await response.json();
    localStorage.setItem('accessToken', data.accessToken);
    return data;
  },

  async refreshToken() {
    const response = await fetch(`${API_URL}/refresh`, {
      method: 'POST',
      credentials: 'include'
    });
    
    if (!response.ok) {
      throw new Error('Failed to refresh token');
    }
    
    const data = await response.json();
    localStorage.setItem('accessToken', data.accessToken);
    return data;
  },

  async logout() {
    const token = localStorage.getItem('accessToken');
    await fetch(`${API_URL}/logout`, {
      method: 'POST',
      headers: { 'Authorization': `Bearer ${token}` },
      credentials: 'include'
    });
    
    localStorage.removeItem('accessToken');
  }
};

// Axios interceptor for automatic token refresh
import axios from 'axios';

axios.interceptors.response.use(
  (response) => response,
  async (error) => {
    const originalRequest = error.config;
    
    if (error.response?.status === 401 && !originalRequest._retry) {
      originalRequest._retry = true;
      
      try {
        await authService.refreshToken();
        const token = localStorage.getItem('accessToken');
        originalRequest.headers['Authorization'] = `Bearer ${token}`;
        return axios(originalRequest);
      } catch (refreshError) {
        // Redirect to login
        window.location.href = '/login';
        return Promise.reject(refreshError);
      }
    }
    
    return Promise.reject(error);
  }
);
```

## Advanced: Using Admin Entity

```csharp
// Create separate admin controller
[Route("api/admin/auth")]
public class AdminAuthController : AuthController<Admin>
{
    public AdminAuthController(
        IAuthService<Admin> authService, 
        IOptions<AuthPackageOptions> options) 
        : base(authService, options)
    {
    }
}

// Register admin repositories in Program.cs
builder.Services.AddScoped<IUserRepository<Admin>, AdminRepository>();
builder.Services.AddScoped<IRefreshTokenRepository<Admin>, AdminRefreshTokenRepository>();
```

## Troubleshooting

### Issue: CORS errors
**Solution**: Ensure your frontend origin is added to the CORS policy and `credentials: 'include'` is set in fetch requests.

### Issue: Cookies not being set
**Solution**: 
- Ensure `Secure: true` is only used with HTTPS
- Set `SameSite: "None"` for cross-origin requests
- Use `credentials: 'include'` in frontend requests

### Issue: Token refresh fails
**Solution**: Check that the refresh token cookie is being sent with the request and hasn't expired.

## Next Steps

- Implement email verification
- Add password reset functionality
- Customize user properties
- Add role-based authorization
- Implement two-factor authentication
