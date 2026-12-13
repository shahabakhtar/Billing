using Billing.Application.Emails;

namespace Billing.Infrastructure.Emails;

/// <summary>Renders the model's template and puts the email in the outbox, saved by the caller's next SaveChanges.</summary>
public sealed class EmailService : IEmailService
{
    private readonly EmailTemplateRenderer _renderer;
    private readonly IEmailOutbox _outbox;

    public EmailService(EmailTemplateRenderer renderer, IEmailOutbox outbox)
    {
        _renderer = renderer;
        _outbox = outbox;
    }

    public async Task QueueAsync<TModel>(string toEmail, string toName, TModel model, Guid? attachedInvoiceId = null) where TModel : class, IEmailModel
    {
        var email = await _renderer.RenderAsync(model);
        _outbox.Queue(new EmailMessage(toEmail, toName, email.Subject, email.Html) { AttachedInvoiceId = attachedInvoiceId });
    }
}
