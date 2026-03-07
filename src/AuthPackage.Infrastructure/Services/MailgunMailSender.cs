using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Net.Http;
using System.Text;

namespace AuthPackage.Infrastructure.Services;

/// <summary>
/// Sends transactional emails via the Mailgun v3 REST API.
/// Requires AUTH_MAILGUN_DOMAIN and AUTH_MAILGUN_API_KEY to be configured.
/// </summary>
public class MailgunMailSender : IMailSender
{
    private readonly AuthPackageOptions _options;
    private readonly HttpClient _http;
    private readonly ILogger<MailgunMailSender> _logger;

    public MailgunMailSender(
        IOptions<AuthPackageOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<MailgunMailSender> logger)
    {
        _options = options.Value;
        _http = httpClientFactory.CreateClient("AuthPackage.Mailgun");
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        var domain = _options.PasswordReset.MailgunDomain;
        var apiKey = _options.PasswordReset.MailgunApiKey;
        var from = _options.PasswordReset.FromAddress
                   ?? $"noreply@{domain}";

        if (string.IsNullOrEmpty(domain) || string.IsNullOrEmpty(apiKey))
        {
            _logger.LogWarning(
                "[MailgunMailSender] Cannot send email: AUTH_MAILGUN_DOMAIN or AUTH_MAILGUN_API_KEY is not configured.");
            return;
        }

        var form = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("from",    from),
            new KeyValuePair<string, string>("to",      to),
            new KeyValuePair<string, string>("subject", subject),
            new KeyValuePair<string, string>("html",    htmlBody),
        });

        var auth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"api:{apiKey}"));
        var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.mailgun.net/v3/{domain}/messages")
        {
            Content = form
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);

        try
        {
            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                _logger.LogError(
                    "[MailgunMailSender] Mailgun returned {Status}: {Body}",
                    (int)response.StatusCode, body);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[MailgunMailSender] Failed to send email to {To}", to);
        }
    }
}
