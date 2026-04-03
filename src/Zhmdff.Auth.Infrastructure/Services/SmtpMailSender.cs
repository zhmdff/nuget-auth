using Microsoft.Extensions.Options;
using MailKit.Net.Smtp;
using MimeKit;

namespace Zhmdff.Auth;

public class SmtpMailSender : IMailSender
{
    private readonly AuthPackageOptions _options;

    public SmtpMailSender(IOptions<AuthPackageOptions> options)
    {
        _options = options.Value;
    }

    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        var message = new MimeMessage();
        var from = _options.PasswordReset.FromAddress ?? $"noreply@{_options.PasswordReset.Smtp.Host}";
        
        message.From.Add(new MailboxAddress(from, from));
        message.To.Add(new MailboxAddress(to, to));
        message.Subject = subject;

        message.Body = new TextPart("html")
        {
            Text = htmlBody
        };

        using var client = new SmtpClient();
        
        // For development/test purposes, we might want to skip certificate validation
        // client.ServerCertificateValidationCallback = (s, c, h, e) => true;

        await client.ConnectAsync(
            _options.PasswordReset.Smtp.Host, 
            _options.PasswordReset.Smtp.Port, 
            _options.PasswordReset.Smtp.UseSsl);

        if (!string.IsNullOrEmpty(_options.PasswordReset.Smtp.Username))
        {
            await client.AuthenticateAsync(_options.PasswordReset.Smtp.Username, _options.PasswordReset.Smtp.Password);
        }

        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }
}
