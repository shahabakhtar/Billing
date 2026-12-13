    using Billing.Application.Config;
    using Billing.Application.Emails;
    using Billing.Core.Domain.Entities.Emails;
    using Billing.Infrastructure.Persistence;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    namespace Billing.Infrastructure.Emails;

    /// <summary>
    /// Sends the emails that are due. Each email is claimed with a row lock (FOR UPDATE SKIP LOCKED), so two API
    /// instances never send the same email, and each result is committed on its own, so a crash loses at most one.
    /// </summary>
    public sealed class EmailOutboxProcessor
    {
        private readonly AppDbContext _context;
        private readonly IEmailSender _sender;
        private readonly IInvoicePdfRenderer _invoicePdfs;
        private readonly EmailOutboxConfig _options;
        private readonly ILogger<EmailOutboxProcessor> _logger;

        public EmailOutboxProcessor(
            AppDbContext context,
            IEmailSender sender,
            IInvoicePdfRenderer invoicePdfs,
            IOptions<EmailOutboxConfig> options,
            ILogger<EmailOutboxProcessor> logger)
        {
            _context = context;
            _sender = sender;
            _invoicePdfs = invoicePdfs;
            _options = options.Value;
            _logger = logger;
        }

        /// <summary>Sends up to BatchSize due emails. Returns how many were tried.</summary>
        public async Task<int> ProcessDueAsync(CancellationToken cancellationToken)
        {
            var tried = 0;
            while (tried < Math.Max(1, _options.BatchSize) && await ProcessNextAsync(cancellationToken))
                tried++;
            return tried;
        }

        private async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var pending = (int)EmailOutboxStatus.Pending;

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // ToListAsync runs this SQL exactly as written; composing LINQ on top would wrap it in a subquery.
            var claimed = await _context.EmailOutboxMessages
                .FromSql($"""
                    SELECT * FROM "EmailOutbox"
                    WHERE "Status" = {pending} AND "NextAttemptAt" <= {now}
                    ORDER BY "NextAttemptAt"
                    LIMIT 1
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(cancellationToken);
            var message = claimed.FirstOrDefault();
            if (message == null)
                return false;

            var result = await SendAsync(message, cancellationToken);

            var finishedAt = DateTime.UtcNow;
            message.Attempts++;
            if (result.Success)
            {
                message.Status = EmailOutboxStatus.Sent;
                message.SentAt = finishedAt;
                message.LastError = null;
            }
            else if (EmailRetryPolicy.ShouldGiveUp(message.Attempts, _options.MaxAttempts))
            {
                message.Status = EmailOutboxStatus.Failed;
                message.LastError = result.Error;
                _logger.LogError("Email {EmailId} to {ToEmail} failed after {Attempts} attempts: {Error}",
                    message.Id, message.ToEmail, message.Attempts, result.Error);
            }
            else
            {
                message.NextAttemptAt = EmailRetryPolicy.NextAttemptAt(message.Attempts, finishedAt, _options.RetryBaseDelaySeconds);
                message.LastError = result.Error;
                _logger.LogWarning("Email {EmailId} to {ToEmail} failed (attempt {Attempts}), retrying at {NextAttemptAt}: {Error}",
                    message.Id, message.ToEmail, message.Attempts, message.NextAttemptAt, result.Error);
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _context.ChangeTracker.Clear();
            return true;
        }

        private async Task<EmailSendResult> SendAsync(EmailOutboxMessage message, CancellationToken cancellationToken)
        {
            var attachments = new List<EmailAttachment>();
            if (message.AttachedInvoiceId != null)
            {
                EmailAttachment? pdf;
                try
                {
                    pdf = await _invoicePdfs.RenderAsync(message.AttachedInvoiceId.Value, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    return EmailSendResult.Failed($"Invoice PDF: {exception.GetType().Name}: {exception.Message}");
                }
                if (pdf == null)
                    return EmailSendResult.Failed($"Invoice {message.AttachedInvoiceId} to attach was not found.");
                attachments.Add(pdf);
            }
            return await _sender.SendAsync(
                new EmailMessage(message.ToEmail, message.ToName, message.Subject, message.HtmlBody) { Attachments = attachments },
                cancellationToken);
        }
    }
