1. I havent figured out to how to do 2fa so i left it blank for now but Add a TOTP verification method using a library like
[Otp.NET](http://otp.net/), and expose two new endpoints -- one for setup (/auth/mfa/setup) andonefor verification (/auth/mfa/verify). I will test and configure ts later.
2. Define an interface like I0AuthProvider with methods like
GetAuthUrl() and ExchangeCodeForUser (), then make Google one
implementation of it. Developers can then plug in their own
providers without touching your code:
public interface I0AuthProvider
string ProviderName f get; 3
string GetAuthorizationUrl(string state),
fask<SocialUserInfo> ExchangeCodeAsync(string code),; add gmail smtp too
3. Same pattern as above - you likely already have an
IEmailProvider or similar interface. Just add an
SmtpEmailProvider implementation using .NET's built-in
SmtpCLient or the Mailkit library (preferred):
public class SmtpEmailProvider : IEmailProvider S
public async Task SendAsync(string to, string subjec
using var client = new MimeKit.SmtpClient();
4. Rewrite integration tests in C# using a framework like xUnit
or NUnit with WebApplicationFactory (built [into.NET](http://into.net/) for
integration testing). Everything then lives in one place and runs from the same test runner.
5. Use a decorator pattern or middleware that wraps
AuthService andlogs automatically. No developer can forget
because logging isn't their responsibility anymore.
6. Fix: Use a hardcoded, specific, non-zero GUID reserved only for this purpose, defined as a named constant:
public static readonly Guid EmergencyAccessUserId = new
This makes the intent explicit and eliminates the collision risk
with Guid.Empty.

Important notes: 
1. update readme files after changes and note what users that use previous version of this package should change in their code after updating it.
2. I want this project to be configurable. Sensitive information should configured in env variables non sensitive config should either be configurated when implementing package or env variables.