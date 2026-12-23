using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests;

public class PostgresNamingTests
{
    // The unique-index filters name the column is_deleted, so the README tells PostgreSQL projects to use snake_case.
    [Fact]
    public void SnakeCaseSchema_HasTheColumnUsedByTheUniqueIndexFilters()
    {
        var options = new DbContextOptionsBuilder<AuthDbContext<ZhmdffAuthUser>>()
            .UseNpgsql("Host=unused")
            .UseSnakeCaseNamingConvention()
            .Options;
        using var db = new AuthDbContext<ZhmdffAuthUser>(options);

        var script = db.Database.GenerateCreateScript();

        Assert.Contains("is_deleted boolean NOT NULL", script);
        Assert.Equal(3, script.Split("WHERE is_deleted = false").Length - 1);
        Assert.DoesNotContain("\"IsDeleted\"", script);
    }
}
