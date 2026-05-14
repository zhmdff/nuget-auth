using Microsoft.Extensions.Options;
using MailKit.Net.Smtp;
using MimeKit;
using Microsoft.Extensions.Logging;
using MailKit.Security;

namespace Zhmdff.Auth;

public class SmtpMailSender : IMailSender
{
    private readonly AuthPackageOptions _options;
    private readonly ILogger<SmtpMailSender> _logger;

    public SmtpMailSender(IOptions<AuthPackageOptions> options, ILogger<SmtpMailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        var message = new MimeMessage();
        var from = _options.PasswordReset.FromAddress ?? $"noreply@{_options.PasswordReset.Smtp.Host}";
        var fromName = _options.ProjectId ?? "Zhmdff Auth";

        message.From.Add(new MailboxAddress(fromName, from));
        message.To.Add(new MailboxAddress(to, to));
        message.Subject = subject;

        message.Body = new TextPart("html")
        {
            Text = htmlBody
        };

        using var client = new SmtpClient();

        try
        {
            // Use Auto to let MailKit decide between StartTls (587) or Ssl (465)
            await client.ConnectAsync(
                _options.PasswordReset.Smtp.Host,
                _options.PasswordReset.Smtp.Port,
                SecureSocketOptions.Auto);

            if (!string.IsNullOrEmpty(_options.PasswordReset.Smtp.Username))
            {
                await client.AuthenticateAsync(_options.PasswordReset.Smtp.Username, _options.PasswordReset.Smtp.Password);
            }

            await client.SendAsync(message);
            await client.DisconnectAsync(true);
            _logger.LogInformation("[SmtpMailSender] Email successfully sent to {To}", to);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[SmtpMailSender] Failed to send email to {To}. Error: {Message}", to, ex.Message);
            throw;
        }
    }
}
