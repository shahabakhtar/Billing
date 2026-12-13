using System.Net;
using System.Net.Sockets;
using Billing.Application.Config;
using Billing.Application.Emails;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;

namespace Billing.Infrastructure.Emails;

/// <summary>
/// Sends one email over SMTP with MailKit. Every failure is returned as a result (never thrown),
/// so the outbox processor can count the attempt and schedule a retry.
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private const int TimeoutMilliseconds = 30_000;
    private readonly EmailConfiguration _configuration;

    public SmtpEmailSender(IOptions<EmailConfiguration> configuration)
    {
        _configuration = configuration.Value;
    }

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress(_configuration.FromName, _configuration.SenderAddress));
            mime.To.Add(new MailboxAddress(message.ToName, message.ToEmail));
            mime.Subject = message.Subject;
            var body = new BodyBuilder { HtmlBody = message.HtmlBody };
            foreach (var attachment in message.Attachments)
                body.Attachments.Add(attachment.FileName, attachment.Content, ContentType.Parse(attachment.ContentType));
            mime.Body = body.ToMessageBody();

            using var smtp = new SmtpClient
            {
                Timeout = TimeoutMilliseconds,
                // Servers such as EC2/Ubuntu often cannot reach certificate revocation endpoints.
                CheckCertificateRevocation = false
            };

            await ConnectAsync(smtp, cancellationToken);
            if (!string.IsNullOrWhiteSpace(_configuration.Email))
                await smtp.AuthenticateAsync(_configuration.Email, _configuration.Password, cancellationToken);

            // MailKit 5 wraps the message in a SendRequest (it can also carry an explicit envelope).
            await smtp.SendAsync(new SendRequest(mime), cancellationToken);
            await smtp.DisconnectAsync(true, cancellationToken);
            return EmailSendResult.Sent();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return EmailSendResult.Failed($"{exception.GetType().Name}: {exception.Message}");
        }
    }

    /// <summary>
    /// Connects over IPv4 when the host has an IPv4 address: outbound IPv6 is often blocked on cloud servers,
    /// which otherwise shows up as a connect timeout.
    /// </summary>
    private async Task ConnectAsync(SmtpClient smtp, CancellationToken cancellationToken)
    {
        var options = !_configuration.EnableSSL
            ? SecureSocketOptions.None
            : _configuration.SMTPPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

        var addresses = await Dns.GetHostAddressesAsync(_configuration.SMTPServer, cancellationToken);
        var ipv4 = addresses.FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork);
        if (ipv4 == null)
        {
            await smtp.ConnectAsync(_configuration.SMTPServer, _configuration.SMTPPort, options, cancellationToken);
            return;
        }

        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectTimeout.CancelAfter(TimeoutMilliseconds);
            await socket.ConnectAsync(ipv4, _configuration.SMTPPort, connectTimeout.Token);
            await smtp.ConnectAsync(socket, _configuration.SMTPServer, _configuration.SMTPPort, options, cancellationToken);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
