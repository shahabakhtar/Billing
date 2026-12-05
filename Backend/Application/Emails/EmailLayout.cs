using System.Net;

namespace Billing.Application.Emails;

/// <summary>
/// The shared HTML frame for every email: a title, a short body, and an optional call-to-action button.
/// Anything a user typed (names, company names) must pass through <see cref="Text"/> before it goes into the body.
/// </summary>
public static class EmailLayout
{
    /// <summary>HTML-escapes user-supplied text.</summary>
    public static string Text(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    /// <summary>A call-to-action button. Only https/http links are allowed.</summary>
    public static string Button(string label, string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new ArgumentException("Email button links must be absolute http(s) URLs.", nameof(url));

        var href = WebUtility.HtmlEncode(uri.AbsoluteUri);
        return $"""
            <table role="presentation" cellspacing="0" cellpadding="0" style="margin:24px 0">
              <tr><td style="border-radius:6px;background:#2563eb">
                <a href="{href}" style="display:inline-block;padding:12px 24px;color:#ffffff;font-weight:600;text-decoration:none">{Text(label)}</a>
              </td></tr>
            </table>
            <p style="font-size:12px;color:#6b7280">If the button does not work, copy this link into your browser:<br>{href}</p>
            """;
    }

    /// <param name="title">Heading, plain text (escaped here).</param>
    /// <param name="preheader">Preview line shown by mail clients, plain text (escaped here).</param>
    /// <param name="bodyHtml">Trusted HTML built by our code; escape user values with <see cref="Text"/>.</param>
    public static string Render(string title, string preheader, string bodyHtml) => $"""
        <!DOCTYPE html>
        <html>
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>{Text(title)}</title></head>
        <body style="margin:0;padding:0;background:#f3f4f6;font-family:Segoe UI,Arial,sans-serif;color:#111827">
          <span style="display:none;max-height:0;overflow:hidden">{Text(preheader)}</span>
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0"><tr><td align="center" style="padding:32px 16px">
            <table role="presentation" width="560" cellspacing="0" cellpadding="0" style="max-width:560px;background:#ffffff;border-radius:8px">
              <tr><td style="padding:32px">
                <h1 style="margin:0 0 16px;font-size:20px">{Text(title)}</h1>
                {bodyHtml}
              </td></tr>
            </table>
            <p style="font-size:12px;color:#9ca3af">This is an automated message. Please do not reply.</p>
          </td></tr></table>
        </body>
        </html>
        """;
}
