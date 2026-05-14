using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class GmailSmtpMailSender : SmtpMailSender
{
    public GmailSmtpMailSender(IOptions<AuthPackageOptions> options, ILogger<GmailSmtpMailSender> logger) 
        : base(options, logger)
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
