using Xunit;
using Moq;
using Zhmdff.Auth;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth.Tests.Strategies;

public class ClaimsTransformerTests
{
    private static TokenGenerator CreateGenerator(IClaimsTransformer transformer)
    {
        var opts = new AuthPackageOptions();
        opts.Jwt.SecretKey = "12345678901234567890123456789012";
        opts.Jwt.Issuer = "test";
        opts.Jwt.Audience = "test";
        var mockOpts = new Mock<IOptions<AuthPackageOptions>>();
        mockOpts.Setup(o => o.Value).Returns(opts);
        return new TokenGenerator(opts.Jwt, opts.Role, mockOpts.Object, transformer);
    }

    [Fact]
    public void DefaultClaimsTransformer_IsNoOp()
    {
        var transformer = new DefaultClaimsTransformer();
        var user = new ZhmdffAuthUser { Id = Guid.NewGuid(), Email = "test@example.com" };
        var claims = new List<Claim> { new(ClaimTypes.Email, "test@example.com") };

        var result = transformer.Transform(user, claims).ToList();

        Assert.Single(result);
        Assert.Equal("test@example.com", result[0].Value);
    }

    [Fact]
    public void CustomTransformer_CanRemoveEmailClaim()
    {
        var removingTransformer = new RemoveEmailTransformer();
        var generator = CreateGenerator(removingTransformer);
        var user = new ZhmdffAuthUser { Id = Guid.NewGuid(), Email = "secret@example.com" };

        var token = generator.GenerateAccessToken(user, new[] { "User" }, Enumerable.Empty<string>());

        var handler = new JwtSecurityTokenHandler();
        var parsed = handler.ReadJwtToken(token);
        // ReadJwtToken returns raw JWT claim names; email is "email" in JWT short form
        Assert.DoesNotContain(parsed.Claims, c =>
            c.Type == "email" ||
            c.Type == ClaimTypes.Email ||
            c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");
    }

    [Fact]
    public void CustomTransformer_CanAddClaim()
    {
        var addingTransformer = new AddTenantTransformer();
        var generator = CreateGenerator(addingTransformer);
        var user = new ZhmdffAuthUser { Id = Guid.NewGuid(), Email = "test@example.com" };

        var token = generator.GenerateAccessToken(user, new[] { "User" }, Enumerable.Empty<string>());

        var handler = new JwtSecurityTokenHandler();
        var parsed = handler.ReadJwtToken(token);
        Assert.Contains(parsed.Claims, c => c.Type == "tenant_id" && c.Value == "acme");
    }

    private class RemoveEmailTransformer : IClaimsTransformer
    {
        public IEnumerable<Claim> Transform(BaseAuthUser user, List<Claim> baseClaims)
            => baseClaims.Where(c =>
                c.Type != ClaimTypes.Email &&
                c.Type != "email" &&
                c.Type != "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");
    }

    private class AddTenantTransformer : IClaimsTransformer
    {
        public IEnumerable<Claim> Transform(BaseAuthUser user, List<Claim> baseClaims)
        {
            baseClaims.Add(new Claim("tenant_id", "acme"));
            return baseClaims;
        }
    }
}
