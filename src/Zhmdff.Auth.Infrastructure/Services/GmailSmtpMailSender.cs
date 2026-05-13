using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class GmailSmtpMailSender : SmtpMailSender
{
    public GmailSmtpMailSender(IOptions<AuthPackageOptions> options) : base(options)
    {
        // Pre-configure Gmail settings if not already set
        if (string.IsNullOrEmpty(options.Value.PasswordReset.Smtp.Host))
        {
            options.Value.PasswordReset.Smtp.Host = "smtp.gmail.com";
            options.Value.PasswordReset.Smtp.Port = 587;
            options.Value.PasswordReset.Smtp.UseSsl = true;
        }
    }
}
