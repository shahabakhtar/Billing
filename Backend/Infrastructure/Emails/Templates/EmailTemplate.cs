using Billing.Application.Emails;
using Microsoft.AspNetCore.Components;

namespace Billing.Infrastructure.Emails.Templates;

/// <summary>
/// Base of every email template: <c>@inherits EmailTemplate&lt;MyEmail&gt;</c> in a .razor file in this folder.
/// The renderer finds the template by its model type, so each <see cref="IEmailModel"/> has exactly one.
/// A template wraps its content in <c>EmailLayout</c>, whose Title is the email's subject.
/// </summary>
public abstract class EmailTemplate<TModel> : ComponentBase where TModel : class, IEmailModel
{
    [Parameter, EditorRequired]
    public TModel Model { get; set; } = default!;
}

/// <summary>Collects what a template says about the email itself while it renders (the subject).</summary>
public sealed class EmailContext
{
    public string? Subject { get; set; }
}
