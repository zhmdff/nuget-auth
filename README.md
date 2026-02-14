# AuthPackage - Comprehensive Authentication Library

A complete, production-ready authentication package for ASP.NET Core applications with JWT tokens, refresh tokens, audit logging, and advanced security features.

## Features

✅ **Flexible User Authentication**
- Support for Email, Username, or Phone Number login
- Separate User and Admin entities
- Customizable user properties

✅ **Security Features**
- JWT Access Tokens & Refresh Tokens
- Token Family Tracking (prevents token reuse attacks)
- Account Lockout after failed attempts
- Password hashing with BCrypt
- Audit logging for all authentication events

✅ **Built-in Functionality**
- Register, Login, Logout
- Refresh Token rotation
- Forgot Password & Reset Password (extensible)
- Change Password
- Email Verification (extensible)

✅ **Middleware**
- Exception handling
- Request logging
- JWT authentication

✅ **Background Services**
- Automatic cleanup of expired tokens

## Installation

### Option 1: Local NuGet Package

1. Build the package:
```powershell
cd C:\Projects\AuthPackage
dotnet pack -c Release
```

2. Add local NuGet source (one-time setup):
```powershell
dotnet nuget add source "C:\Projects\AuthPackage\bin\Release" --name "LocalPackages"
```

3. Install in your project:
```powershell
dotnet add package MyCompany.AuthPackage
```

### Option 2: Private NuGet Feed

1. Push to your private NuGet server:
```powershell
dotnet nuget push bin/Release/MyCompany.AuthPackage.1.0.0.nupkg --source https://your-nuget-server.com --api-key YOUR_API_KEY
```

2. Install in your project:
```powershell
dotnet add package MyCompany.AuthPackage --source https://your-nuget-server.com
```

## Quick Start

### 1. Configure appsettings.json

```json
{
  "AuthPackage": {
    "JwtSettings": {
      "Secret": "your-super-secret-key-min-32-characters-long",
      "Issuer": "your-app-name",
      "Audience": "your-app-frontend",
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
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=MyAppDb;Trusted_Connection=True;"
  }
}
```

### 2. Create Your DbContext

```csharp
using AuthPackage.Entities;
using Microsoft.EntityFrameworkCore;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) 
        : base(options) { }

    public DbSet<User> Users { get; set; }
    public DbSet<Admin> Admins { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure User table
        modelBuilder.Entity<User>().ToTable("Users");
        modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();
        modelBuilder.Entity<User>().HasIndex(u => u.PhoneNumber).IsUnique();

        // Configure Admin table
        modelBuilder.Entity<Admin>().ToTable("Admins");
        modelBuilder.Entity<Admin>().HasIndex(a => a.Email).IsUnique();
        modelBuilder.Entity<Admin>().HasIndex(a => a.Username).IsUnique();

        // Configure RefreshToken
        modelBuilder.Entity<RefreshToken>().HasIndex(rt => rt.TokenHash);
        modelBuilder.Entity<RefreshToken>().HasIndex(rt => rt.TokenFamily);

        // Configure AuditLog
        modelBuilder.Entity<AuditLog>().HasIndex(al => al.UserId);
        modelBuilder.Entity<AuditLog>().HasIndex(al => al.TimestampUtc);
    }
}
```

### 3. Implement Repositories

```csharp
using AuthPackage.Entities;
using AuthPackage.Interfaces;
using Microsoft.EntityFrameworkCore;

// User Repository
public class UserRepository : IUserRepository<User>
{
    private readonly ApplicationDbContext _context;

    public UserRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        return await _context.Users.FindAsync(id);
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
    }

    public async Task<User?> GetByPhoneNumberAsync(string phoneNumber)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);
    }

    public async Task<User?> GetByIdentifierAsync(string identifier)
    {
        return await _context.Users.FirstOrDefaultAsync(u => 
            u.Email == identifier || 
            u.Username == identifier || 
            u.PhoneNumber == identifier);
    }

    public async Task<User?> ValidateCredentialsAsync(string identifier, string password)
    {
        var user = await GetByIdentifierAsync(identifier);
        if (user == null || !user.IsActive)
            return null;

        return BCrypt.Net.BCrypt.Verify(password, user.PasswordHash) ? user : null;
    }

    public async Task<User> CreateAsync(User user)
    {
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        return user;
    }

    public async Task UpdateAsync(User user)
    {
        _context.Users.Update(user);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var user = await GetByIdAsync(id);
        if (user != null)
        {
            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
        }
    }
}

// RefreshToken Repository
public class RefreshTokenRepository : IRefreshTokenRepository<User>
{
    private readonly ApplicationDbContext _context;

    public RefreshTokenRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash)
    {
        return await _context.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash);
    }

    public async Task<RefreshToken?> ValidateRefreshTokenAsync(string token)
    {
        var tokenHash = BCrypt.Net.BCrypt.HashPassword(token);
        return await _context.RefreshTokens.FirstOrDefaultAsync(rt => 
            rt.TokenHash == tokenHash && 
            !rt.IsRevoked && 
            rt.ExpiresAt > DateTime.UtcNow);
    }

    public async Task SaveRefreshTokenAsync(
        int userId, 
        string token, 
        DateTime expiresAt, 
        string? tokenFamily = null, 
        string? replacedByToken = null, 
        string? ipAddress = null, 
        string? userAgent = null)
    {
        var tokenHash = BCrypt.Net.BCrypt.HashPassword(token);
        var refreshToken = new RefreshToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            TokenFamily = tokenFamily ?? Guid.NewGuid().ToString(),
            ReplacedByToken = replacedByToken,
            ExpiresAt = expiresAt,
            CreatedAt = DateTime.UtcNow,
            IpAddress = ipAddress,
            UserAgent = userAgent
        };

        _context.RefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync();
    }

    public async Task RevokeRefreshTokenAsync(string token)
    {
        var tokenHash = BCrypt.Net.BCrypt.HashPassword(token);
        var refreshToken = await _context.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash);
        if (refreshToken != null)
        {
            refreshToken.IsRevoked = true;
            refreshToken.RevokedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }

    public async Task RevokeTokenFamilyAsync(string tokenFamily)
    {
        var tokens = await _context.RefreshTokens
            .Where(rt => rt.TokenFamily == tokenFamily)
            .ToListAsync();

        foreach (var token in tokens)
        {
            token.IsRevoked = true;
            token.RevokedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
    }

    public async Task<int> DeleteExpiredTokensAsync()
    {
        var expiredTokens = await _context.RefreshTokens
            .Where(rt => rt.ExpiresAt < DateTime.UtcNow || rt.IsRevoked)
            .ToListAsync();

        _context.RefreshTokens.RemoveRange(expiredTokens);
        await _context.SaveChangesAsync();

        return expiredTokens.Count;
    }
}

// AuditLog Repository
public class AuditLogRepository : IAuditLogRepository
{
    private readonly ApplicationDbContext _context;

    public AuditLogRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task LogEventAsync(AuditLog auditLog)
    {
        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<AuditLog>> GetUserAuditLogsAsync(int userId, int count = 10)
    {
        return await _context.AuditLogs
            .Where(al => al.UserId == userId)
            .OrderByDescending(al => al.TimestampUtc)
            .Take(count)
            .ToListAsync();
    }

    public async Task<IEnumerable<AuditLog>> GetRecentFailedLoginsAsync(int userId, int minutes = 60)
    {
        var cutoffTime = DateTime.UtcNow.AddMinutes(-minutes);
        return await _context.AuditLogs
            .Where(al => al.UserId == userId && 
                         al.EventType == "Login" && 
                         !al.Success && 
                         al.TimestampUtc > cutoffTime)
            .OrderByDescending(al => al.TimestampUtc)
            .ToListAsync();
    }
}
```

### 4. Configure Program.cs

```csharp
using AuthPackage.Entities;
using AuthPackage.Extensions;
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

// Add AuthPackage
builder.Services.AddAuthPackage<User>(builder.Configuration);
builder.Services.AddTokenCleanupService<User>();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:3000", "https://your-frontend.com")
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

// Use AuthPackage middleware
app.UseAuthPackage();

app.MapControllers();

app.Run();
```

### 5. Create Your Auth Controller

```csharp
using AuthPackage.Controllers;
using AuthPackage.Entities;
using AuthPackage.Interfaces;
using AuthPackage.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

[Route("api/auth")]
public class MyAuthController : AuthController<User>
{
    public MyAuthController(IAuthService<User> authService, IOptions<AuthPackageOptions> options) 
        : base(authService, options)
    {
    }

    // You can add custom endpoints here if needed
}
```

### 6. Run Migrations

```powershell
dotnet ef migrations add InitialCreate
dotnet ef database update
```

## Usage Examples

### Frontend Integration (JavaScript/TypeScript)

```typescript
// Register
const register = async (email: string, password: string, fullName: string) => {
  const response = await fetch('https://your-api.com/api/auth/register', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    credentials: 'include', // Important for cookies
    body: JSON.stringify({ identifier: email, password, fullName })
  });
  
  const data = await response.json();
  localStorage.setItem('accessToken', data.accessToken);
  return data;
};

// Login
const login = async (identifier: string, password: string) => {
  const response = await fetch('https://your-api.com/api/auth/login', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    credentials: 'include',
    body: JSON.stringify({ identifier, password })
  });
  
  const data = await response.json();
  localStorage.setItem('accessToken', data.accessToken);
  return data;
};

// Refresh Token
const refreshToken = async () => {
  const response = await fetch('https://your-api.com/api/auth/refresh', {
    method: 'POST',
    credentials: 'include'
  });
  
  const data = await response.json();
  localStorage.setItem('accessToken', data.accessToken);
  return data;
};

// Logout
const logout = async () => {
  await fetch('https://your-api.com/api/auth/logout', {
    method: 'POST',
    headers: { 'Authorization': `Bearer ${localStorage.getItem('accessToken')}` },
    credentials: 'include'
  });
  
  localStorage.removeItem('accessToken');
};
```

## Advanced Configuration

### Using Admin Entity

```csharp
// In Program.cs, use Admin instead of User
builder.Services.AddAuthPackage<Admin>(builder.Configuration);

// Create AdminRepository implementing IUserRepository<Admin>
// Create separate controller for admin authentication
```

### Custom User Properties

```csharp
// Extend the User entity
public class CustomUser : User
{
    public string? CompanyName { get; set; }
    public string? Department { get; set; }
}

// Use CustomUser in your application
builder.Services.AddAuthPackage<CustomUser>(builder.Configuration);
```

## Security Best Practices

1. **Always use HTTPS in production**
2. **Use strong JWT secrets** (minimum 32 characters)
3. **Enable CORS only for trusted origins**
4. **Set secure cookie options** (HttpOnly, Secure, SameSite)
5. **Implement rate limiting** on auth endpoints
6. **Enable audit logging** to track suspicious activity
7. **Regularly rotate JWT secrets**
8. **Use token family tracking** to prevent token reuse attacks

## License

MIT License - Feel free to use in your projects

## Support

For issues and questions, please open an issue on GitHub or contact support.
