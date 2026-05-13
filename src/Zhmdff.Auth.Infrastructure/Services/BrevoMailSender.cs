

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

/// <summary>
/// Sends transactional emails via the Brevo (Sendinblue) v3 REST API.
/// Requires AUTH_BREVO_API_KEY to be configured.
/// </summary>
public class BrevoMailSender : IMailSender
{
    private readonly AuthPackageOptions _options;
    private readonly HttpClient _http;
    private readonly ILogger<BrevoMailSender> _logger;

    public BrevoMailSender(
        IOptions<AuthPackageOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<BrevoMailSender> logger)
    {
        _options = options.Value;
        _http = httpClientFactory.CreateClient("Zhmdff.Auth.Brevo");
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        var apiKey = _options.PasswordReset.BrevoApiKey;
        var fromEmail = _options.PasswordReset.FromAddress ?? "noreply@example.com";

        if (string.IsNullOrEmpty(apiKey))
        {
            _logger.LogWarning("[BrevoMailSender] Cannot send email: AUTH_BREVO_API_KEY is not configured.");
            return;
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", apiKey);

        var payload = new BrevoEmailRequest
        {
            Sender = new BrevoContact { Email = fromEmail, Name = "Auth Service" },
            To = new List<BrevoContact> { new BrevoContact { Email = to } },
            Subject = subject,
            HtmlContent = htmlBody
        };

        request.Content = JsonContent.Create(payload);

        try
        {
            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                _logger.LogError(
                    "[BrevoMailSender] Brevo returned {Status}: {Body}",
                    (int)response.StatusCode, body);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[BrevoMailSender] Failed to send email to {To}", to);
        }
    }

    private class BrevoEmailRequest
    {
        [JsonPropertyName("sender")]
        public BrevoContact Sender { get; set; } = new();

        [JsonPropertyName("to")]
        public List<BrevoContact> To { get; set; } = new();

        [JsonPropertyName("subject")]
        public string Subject { get; set; } = string.Empty;

        [JsonPropertyName("htmlContent")]
        public string HtmlContent { get; set; } = string.Empty;
    }

    private class BrevoContact
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }
    }
}
