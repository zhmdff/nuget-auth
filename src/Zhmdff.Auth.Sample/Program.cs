using Zhmdff.Auth;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Register Zhmdff.Auth
// For testing, we use in-memory DB
builder.Services.AddAuthPackage<ZhmdffAuthUser>(builder.Configuration, opt => {
    opt.Database.Provider = "mssql"; // Or whatever default
    opt.Database.ConnectionString = "Server=(localdb)\\MSSQLLocalDB;Database=auth_db_3;Trusted_Connection=True;Encrypt=False";
    opt.RefreshToken.TokenCleanupIntervalHours = 1;
});

var app = builder.Build();

// Ensure Database is created (for Sample integration tests)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext<ZhmdffAuthUser>>();
    // Wipe and recreate for a clean test state every time the sample host starts
    db.Database.EnsureDeleted();
    db.Database.EnsureCreated();
}

// Use Zhmdff.Auth
app.UseAuthPackage<ZhmdffAuthUser>(applyMigrationsOnStartup: false);
app.UseAuthentication();
app.UseAuthorization();

// Map Endpoints
app.MapAuthEndpoints<ZhmdffAuthUser>();
app.MapAdminEndpoints<ZhmdffAuthUser>();

app.MapGet("/", () => "Zhmdff.Auth Sample Host is Running!");

app.Run();

public partial class Program { }
