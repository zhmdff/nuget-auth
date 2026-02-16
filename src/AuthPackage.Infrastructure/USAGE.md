# Usage Guide: AuthPackage.Infrastructure

This guide covers the implementation details and customization options for the **Infrastructure** layer.

## 1. Database Configuration

### Using the Generic DbContext
You can either use `AuthDbContext<TUser>` directly or inherit from it if you need to add more tables to your application.

```csharp
// Option A: Direct use
services.AddDbContext<AuthDbContext<ApplicationUser>>(options =>
    options.UseSqlServer(connectionString));

// Option B: Inheritance
public class AppDbContext : AuthDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    
    public DbSet<Product> Products { get; set; }
}
```

### Automatic Indexing
The `AuthDbContext` automatically creates unique indexes for:
- `BaseAuthUser.Email`
- `BaseAuthUser.Username`
- `RefreshToken.TokenHash` (SHA256)

## 2. Default Strategies

### Token Hashing (SHA256)
Refresh tokens are stored as **SHA256 hashes**. This is handled automatically by the `TokenGenerator`. When a user provides a raw refresh token, it is hashed before searching the database.

```csharp
// Example of manual hashing if needed (via ITokenGenerator)
var hash = _tokenGenerator.HashRefreshToken(rawToken);
var tokenRecord = await _tokenRepository.GetByHashAsync(hash);
```

### Password Hashing
By default, the package uses `BCrypt.Net` for password hashing. You can configure the work factor or other settings via the `BCryptPasswordHasher` if you override the registration.

## 3. Transaction Management
Multi-step operations in `AuthService` (like `LoginAsync` or `RegisterAsync`) use explicit transactions:

```csharp
await using var transaction = await _context.Database.BeginTransactionAsync();
try {
    // 1. Create User
    // 2. Log Audit
    // 3. Generate Tokens
    await _context.SaveChangesAsync();
    await transaction.CommitAsync();
} catch {
    await transaction.RollbackAsync();
}
```

## 4. Background Token Cleanup
The `TokenCleanupService` is a `BackgroundService` that runs periodically. By default, it is registered when you call `AddAuthPackage` in the Web layer.

If you are using Infrastructure in a non-web project (e.g., a Console app or Worker), register it manually:
```csharp
services.AddHostedService<TokenCleanupService<ApplicationUser>>();
```
