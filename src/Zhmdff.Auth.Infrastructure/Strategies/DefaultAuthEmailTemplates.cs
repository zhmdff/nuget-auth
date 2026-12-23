namespace Zhmdff.Auth;

public class DefaultAuthEmailTemplates : IAuthEmailTemplates
{
    public AuthEmail PasswordReset(BaseAuthUser user, string code, int expiryMinutes) =>
        new("Your password reset code", Build("Password Reset", "reset your password", code, expiryMinutes));

    public AuthEmail EmailConfirmation(BaseAuthUser user, string code, int expiryMinutes) =>
        new("Your confirmation code", Build("Confirm your email", "confirm your email", code, expiryMinutes));

    private static string Build(string title, string action, string code, int expiryMinutes) => $"""
        <!DOCTYPE html>
        <html>
            <body style="font-family:Arial,sans-serif;background:#f4f4f4;padding:40px 0">
                <div style="max-width:480px;margin:auto;background:#fff;border-radius:8px;padding:32px;box-shadow:0 2px 8px rgba(0,0,0,.08)">
                    <h2 style="margin:0 0 8px">{title}</h2>
                    <p style="color:#555">Use the code below to {action}. It expires in <strong>{expiryMinutes} minutes</strong>.</p>
                    <div style="text-align:center;background:#f0f4ff;border-radius:8px;padding:24px;margin:24px 0">
                        <span style="font-size:1.5rem;font-weight:700;letter-spacing:0.2rem;color:#3b5bdb">{code}</span>
                    </div>
                    <p style="color:#888;font-size:0.85rem">If you did not request this, you can safely ignore this email.</p>
                    <hr style="border:none;border-top:1px solid #eee;margin:24px 0">
                    <small style="color:#aaa">&copy; {DateTime.UtcNow.Year} Zhmdff.Auth</small>
                </div>
            </body>
        </html>
    """;
}
