using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Seasbroker.Modules.Charter.Application;

public interface ICharterEmailSender
{
    /// <summary>Sends a plain-text email. Does nothing when SMTP is not configured; never throws.</summary>
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

/// <summary>
/// SMTP email, configured under "Smtp" (Host, Port, User, Password, From, EnableSsl). With no Host the
/// platform simply runs on in-site notifications.
/// </summary>
public class SmtpCharterEmailSender : ICharterEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpCharterEmailSender> _logger;

    public SmtpCharterEmailSender(IConfiguration config, ILogger<SmtpCharterEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        var s = _config.GetSection("Smtp");
        var host = s["Host"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(to)) return;

        try
        {
            using var client = new SmtpClient(host, s.GetValue("Port", 587)) { EnableSsl = s.GetValue("EnableSsl", true) };
            if (!string.IsNullOrWhiteSpace(s["User"])) client.Credentials = new NetworkCredential(s["User"], s["Password"]);
            var from = s["From"] ?? s["User"] ?? "no-reply@seasbroker.com";
            using var mail = new MailMessage(from, to, $"[Seasbroker] {subject}", body);
            await client.SendMailAsync(mail, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not email charter notification to a user.");
        }
    }
}
