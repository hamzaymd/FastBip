using System.Net;
using System.Net.Mail;
using System.Text;
using FastBip.Services.Interfaces;

namespace FastBip.Services;

/// <summary>
/// Sends plain-text email over SMTP (STARTTLS on port 587 by default). Any mail
/// host works. Nothing is sent while Email:Host or Email:FromAddress is empty.
/// </summary>
public class EmailService : IEmailService
{
    private const int DefaultPort = 587;

    private readonly ILogger<EmailService> _logger;
    private readonly string _host;
    private readonly int _port;
    private readonly string _username;
    private readonly string _password;
    private readonly string _fromAddress;
    private readonly string _fromName;
    private readonly bool _enableSsl;

    public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
    {
        _logger = logger;
        _host = configuration["Email:Host"]?.Trim() ?? string.Empty;
        _port = configuration.GetValue("Email:Port", DefaultPort);
        _username = configuration["Email:Username"]?.Trim() ?? string.Empty;
        _password = configuration["Email:Password"] ?? string.Empty;
        _fromAddress = configuration["Email:FromAddress"]?.Trim() ?? string.Empty;
        _fromName = configuration["Email:FromName"]?.Trim() ?? "FastBip";

        // STARTTLS is the default. "None" is for a local relay without TLS;
        // never use it with a public mail server.
        var security = configuration["Email:Security"]?.Trim();
        _enableSsl = !string.Equals(
            security, "None", StringComparison.OrdinalIgnoreCase);

        IsConfigured = !string.IsNullOrWhiteSpace(_host)
            && !string.IsNullOrWhiteSpace(_fromAddress);
    }

    public bool IsConfigured { get; }

    public async Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Email sending is not configured (Email:Host and Email:FromAddress are required).");
        }

        using var client = new SmtpClient(_host, _port)
        {
            EnableSsl = _enableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false
        };

        if (!string.IsNullOrEmpty(_username))
            client.Credentials = new NetworkCredential(_username, _password);

        using var mail = new MailMessage
        {
            From = new MailAddress(_fromAddress, _fromName, Encoding.UTF8),
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.Body,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };
        mail.To.Add(message.To);

        _logger.LogInformation(
            "Sending email to {Recipient} via {Host}:{Port}.",
            Mask(message.To),
            _host,
            _port);

        await client.SendMailAsync(mail, cancellationToken);
    }

    private static string Mask(string address)
    {
        var at = address.IndexOf('@');
        return at <= 1 ? "***" : $"{address[0]}***{address[at..]}";
    }
}
