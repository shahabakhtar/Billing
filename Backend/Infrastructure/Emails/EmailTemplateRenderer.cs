using Billing.Application.Emails;
using Billing.Infrastructure.Emails.Templates;
using Billing.Infrastructure.Emails.Templates.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;

namespace Billing.Infrastructure.Emails;

/// <summary>A rendered email: the subject its layout set, and the full HTML document.</summary>
public sealed record RenderedEmail(string Subject, string Html);

/// <summary>
/// Renders email templates (Razor components in Emails/Templates) to HTML with .NET's HtmlRenderer. Values are
/// HTML-encoded by Razor, so user-typed text cannot inject markup.
/// </summary>
public sealed class EmailTemplateRenderer
{
    /// <summary>Model type → its template component, found once from every <see cref="EmailTemplate{TModel}"/>.</summary>
    public static readonly IReadOnlyDictionary<Type, Type> Templates = typeof(EmailTemplateRenderer).Assembly.GetTypes()
        .Where(type => !type.IsAbstract
            && type.BaseType is { IsGenericType: true } baseType
            && baseType.GetGenericTypeDefinition() == typeof(EmailTemplate<>))
        .ToDictionary(type => type.BaseType!.GetGenericArguments()[0]);

    private readonly IServiceProvider _services;
    private readonly ILoggerFactory _loggers;

    public EmailTemplateRenderer(IServiceProvider services, ILoggerFactory loggers)
    {
        _services = services;
        _loggers = loggers;
    }

    public async Task<RenderedEmail> RenderAsync<TModel>(TModel model) where TModel : class, IEmailModel
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!Templates.TryGetValue(typeof(TModel), out var template))
            throw new InvalidOperationException(
                $"There is no email template for {typeof(TModel).Name}. Add a .razor file in Emails/Templates that inherits EmailTemplate<{typeof(TModel).Name}>.");

        var context = new EmailContext();
        await using var renderer = new HtmlRenderer(_services, _loggers);
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<EmailRoot>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(EmailRoot.Context)] = context,
                [nameof(EmailRoot.Template)] = template,
                [nameof(EmailRoot.Parameters)] = new Dictionary<string, object> { [nameof(EmailTemplate<TModel>.Model)] = model }
            }));
            return output.ToHtmlString();
        });

        if (string.IsNullOrWhiteSpace(context.Subject))
            throw new InvalidOperationException($"The {template.Name} email template must wrap its content in EmailLayout, which sets the subject.");

        return new RenderedEmail(context.Subject, html);
    }
}
