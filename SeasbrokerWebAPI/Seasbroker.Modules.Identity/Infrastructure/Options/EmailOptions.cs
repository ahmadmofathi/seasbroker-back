namespace Seasbroker.Modules.Identity.Infrastructure.Options;

/// <summary>
/// SMTP settings used to send password-reset emails. Left empty in appsettings by default;
/// the sending implementation logs instead of sending until they are filled in.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public bool UseSsl { get; set; } = true;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "Seasbroker";

    /// <summary>The public site used to build the link inside the reset email.</summary>
    public string FrontendBaseUrl { get; set; } = "http://localhost:5173";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}
