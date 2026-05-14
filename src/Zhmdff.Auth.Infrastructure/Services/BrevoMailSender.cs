using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

/// <summary>
/// Built-in implementation of IMailSender using Brevo (Sendinblue) API v3.
/// </summary>
public class BrevoMailSender : IMailSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AuthPackageOptions _options;
    private readonly ILogger<BrevoMailSender> _logger;

    public BrevoMailSender(
        IHttpClientFactory httpClientFactory,
        IOptions<AuthPackageOptions> options,
        ILogger<BrevoMailSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        var apiKey = _options.PasswordReset.BrevoApiKey;
        var fromEmail = _options.PasswordReset.FromAddress ?? "noreply@example.com";
        var fromName = _options.ProjectId ?? "Zhmdff Auth";

        if (string.IsNullOrEmpty(apiKey))
        {
            _logger.LogWarning("[BrevoMailSender] Brevo API Key is not configured. Email to {To} was not sent.", to);
            return;
        }

        var client = _httpClientFactory.CreateClient("Zhmdff.Auth.Brevo");
        client.DefaultRequestHeaders.Add("api-key", apiKey);

        var payload = new BrevoEmailPayload
        {
            Sender = new BrevoContact { Name = fromName, Email = fromEmail },
            To = new List<BrevoContact> { new BrevoContact { Email = to } },
            Subject = subject,
            HtmlContent = htmlBody
        };

        try
        {
            var response = await client.PostAsJsonAsync("https://api.brevo.com/v3/smtp/email", payload);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                _logger.LogError("[BrevoMailSender] Failed to send email. Status: {Status}, Error: {Error}", 
                    (int)response.StatusCode, errorBody);
            }
            else
            {
                _logger.LogInformation("[BrevoMailSender] Email successfully sent to {To}", to);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[BrevoMailSender] Exception occurred while sending email to {To}", to);
        }
    }

    private class BrevoEmailPayload
    {
        [JsonPropertyName("sender")]
        public BrevoContact Sender { get; set; } = null!;

        [JsonPropertyName("to")]
        public List<BrevoContact> To { get; set; } = null!;

        [JsonPropertyName("subject")]
        public string Subject { get; set; } = null!;

        [JsonPropertyName("htmlContent")]
        public string HtmlContent { get; set; } = null!;
    }

    private class BrevoContact
    {
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        [JsonPropertyName("email")]
        public string Email { get; set; } = null!;
    }
}
