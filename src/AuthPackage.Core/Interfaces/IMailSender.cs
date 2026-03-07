namespace AuthPackage.Core.Interfaces;

/// <summary>
/// Abstraction for sending transactional emails.
/// The default implementation uses Mailgun; replace with your own
/// by registering a custom <see cref="IMailSender"/> before calling AddAuthPackage.
/// </summary>
public interface IMailSender
{
    /// <summary>
    /// Sends an HTML email.
    /// </summary>
    /// <param name="to">Recipient email address.</param>
    /// <param name="subject">Email subject line.</param>
    /// <param name="htmlBody">Full HTML body of the email.</param>
    Task SendAsync(string to, string subject, string htmlBody);
}
