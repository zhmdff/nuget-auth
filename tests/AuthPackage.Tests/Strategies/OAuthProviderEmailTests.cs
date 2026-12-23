using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Zhmdff.Auth.Tests.Strategies;

public class OAuthProviderEmailTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, string> _answers;
        public StubHandler(Dictionary<string, string> answers) => _answers = answers;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_answers[request.RequestUri!.AbsolutePath], Encoding.UTF8, "application/json")
            });
    }

    private static IHttpClientFactory Factory(Dictionary<string, string> answers)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(new StubHandler(answers)));
        return factory.Object;
    }

    [Theory]
    [InlineData("null", true, true)]
    [InlineData("null", false, false)]
    [InlineData("\"me@example.com\"", true, true)]
    [InlineData("\"me@example.com\"", false, false)]
    public async Task GitHub_ReadsWhetherTheEmailIsVerified(string profileEmail, bool verified, bool expected)
    {
        var provider = new GitHubAuthProvider(Options.Create(new AuthPackageOptions()), Factory(new()
        {
            ["/login/oauth/access_token"] = """{"access_token":"t"}""",
            ["/user"] = $$"""{"id":7,"login":"me","email":{{profileEmail}}}""",
            ["/user/emails"] = $$"""[{"email":"me@example.com","primary":true,"verified":{{verified.ToString().ToLowerInvariant()}}}]""",
        }));

        var user = await provider.ExchangeCodeAsync("code");

        Assert.Equal("me@example.com", user.Email);
        Assert.Equal(expected, user.EmailVerified);
    }

    [Theory]
    [InlineData("me@gmail.com", true, null, true)]
    [InlineData("me@gmail.com", false, null, false)]
    [InlineData("me@company.com", true, "company.com", true)]
    [InlineData("me@company.com", true, null, false)]
    [InlineData("me@notgmail.com", true, null, false)]
    public async Task Google_TrustsOnlyMailboxesItRuns(string email, bool verified, string? hostedDomain, bool expected)
    {
        var hd = hostedDomain == null ? "" : $",\"hd\":\"{hostedDomain}\"";
        var provider = new GoogleAuthProvider(Options.Create(new AuthPackageOptions()), Factory(new()
        {
            ["/token"] = """{"access_token":"t"}""",
            ["/oauth2/v3/userinfo"] = $"{{\"sub\":\"1\",\"email\":\"{email}\",\"email_verified\":{verified.ToString().ToLowerInvariant()}{hd}}}",
        }));

        Assert.Equal(expected, (await provider.ExchangeCodeAsync("code")).EmailVerified);
    }
}
