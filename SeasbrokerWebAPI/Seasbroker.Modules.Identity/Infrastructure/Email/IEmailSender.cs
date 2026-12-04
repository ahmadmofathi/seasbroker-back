namespace Seasbroker.Modules.Identity.Infrastructure.Email;

public interface IEmailSender
{
    Task SendAsync(
        string toAddress,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default);
}
