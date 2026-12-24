namespace FastBip.Services.Interfaces;

public record EmailMessage(string To, string Subject, string Body);

public interface IEmailService
{
    /// <summary>True when SMTP host and sender address are configured.</summary>
    bool IsConfigured { get; }

    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
