using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Identity.Infrastructure.Email;
using Seasbroker.Modules.Identity.Infrastructure.Options;

namespace Seasbroker.Modules.Identity.Application.Services;

public interface IPasswordResetService
{
    /// <summary>
    /// Sends a reset link when the email belongs to an account. Always completes without
    /// revealing whether the account exists, so the endpoint can't be used to probe emails.
    /// </summary>
    Task SendResetLinkAsync(string email, CancellationToken cancellationToken = default);

    Task ResetAsync(string email, string token, string newPassword, CancellationToken cancellationToken = default);
}

public class PasswordResetService : IPasswordResetService
{
    private const string InvalidTokenMessage = "This password reset link is invalid or has expired. Please request a new one.";

    private readonly UserManager<User> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly EmailOptions _emailOptions;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        UserManager<User> userManager,
        IEmailSender emailSender,
        IOptions<EmailOptions> emailOptions,
        ILogger<PasswordResetService> logger)
    {
        _userManager = userManager;
        _emailSender = emailSender;
        _emailOptions = emailOptions.Value;
        _logger = logger;
    }

    public async Task SendResetLinkAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(email.Trim());
        if (user is null || string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var baseUrl = _emailOptions.FrontendBaseUrl.TrimEnd('/');
        var link =
            $"{baseUrl}/reset-password?email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(token)}";

        var html =
            "<p>Hello,</p>" +
            "<p>We received a request to reset your Seasbroker password. Click the link below to choose a new one. " +
            "If you didn't request this, you can safely ignore this email.</p>" +
            $"<p><a href=\"{link}\">Reset your password</a></p>" +
            "<p>— The Seasbroker team</p>";

        try
        {
            await _emailSender.SendAsync(
                user.Email,
                "Reset your Seasbroker password",
                html,
                cancellationToken);
        }
        catch (Exception ex)
        {
            // Swallow so the endpoint can't be used to discover accounts and a mail outage
            // doesn't surface to the customer. The failure is logged for operations.
            _logger.LogError(ex, "Failed to send password reset email to {Email}.", user.Email);
        }
    }

    public async Task ResetAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(email.Trim())
            ?? throw new InvalidOperationException(InvalidTokenMessage);

        var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            var message = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(message) ? InvalidTokenMessage : message);
        }
    }
}
