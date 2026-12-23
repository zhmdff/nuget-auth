namespace Zhmdff.Auth;

public record AuthEmail(string Subject, string HtmlBody);

/// <summary>
/// The texts of the emails the package sends. Register your own before calling AddAuthPackage to change the language or design.
/// The body is sent as HTML: encode user data such as the name.
/// </summary>
public interface IAuthEmailTemplates
{
    AuthEmail PasswordReset(BaseAuthUser user, string code, int expiryMinutes);
    AuthEmail EmailConfirmation(BaseAuthUser user, string code, int expiryMinutes);
}
