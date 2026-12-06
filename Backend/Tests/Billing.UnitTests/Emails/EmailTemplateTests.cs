using Billing.Application.Emails;
using Billing.Infrastructure.Emails;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.UnitTests.Emails;

public class EmailTemplateTests
{
    private static readonly EmailTemplateRenderer Renderer =
        new(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance);

    private static AdminInvitationEmail Invitation(string? note = null, string link = "https://portal.example.com/accept-invitation?token=abc_-1") =>
        new("Ayesha", "Admin User", "Owner", note, link, 7);

    [Fact]
    public void EveryEmailModel_HasExactlyOneTemplate()
    {
        var models = typeof(IEmailModel).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IEmailModel).IsAssignableFrom(type))
            .ToList();

        Assert.NotEmpty(models);
        Assert.All(models, model => Assert.True(EmailTemplateRenderer.Templates.ContainsKey(model), $"{model.Name} has no email template."));
    }

    [Fact]
    public async Task AdminInvitation_FillsInTheValues_AndSetsTheSubject()
    {
        var email = await Renderer.RenderAsync(Invitation(note: "See you on Monday"));

        Assert.Equal("You're invited to the Billing admin portal", email.Subject);
        Assert.StartsWith("<!DOCTYPE html>", email.Html);
        Assert.Contains("Hi Ayesha,", email.Html);
        Assert.Contains("Admin User added you to the Billing admin portal as Owner.", email.Html);
        Assert.Contains("See you on Monday", email.Html);
        Assert.Contains("href=\"https://portal.example.com/accept-invitation?token=abc_-1\"", email.Html);
        Assert.Contains("expires in 7 days", email.Html);
        Assert.Contains("Admin User invited you to the Billing admin portal", email.Html);
    }

    [Fact]
    public async Task AdminInvitation_LeavesOutTheNoteBlock_WhenThereIsNoNote()
    {
        var email = await Renderer.RenderAsync(Invitation(note: "  "));

        Assert.DoesNotContain("border-left:3px", email.Html);
    }

    [Fact]
    public async Task Templates_EscapeTypedText_SoNobodyCanInjectMarkup()
    {
        var model = Invitation(note: "<script>alert('x')</script> & Co") with { InviterName = "<b>Eve</b>" };

        var email = await Renderer.RenderAsync(model);

        Assert.DoesNotContain("<script>", email.Html);
        Assert.DoesNotContain("<b>Eve</b>", email.Html);
        Assert.Contains("&lt;script&gt;", email.Html);
        Assert.Contains("&amp; Co", email.Html);
        Assert.Contains("&lt;b&gt;Eve&lt;/b&gt;", email.Html);
    }

    [Fact]
    public async Task Button_EncodesTheLink()
    {
        var email = await Renderer.RenderAsync(Invitation(link: "https://portal.example.com/accept-invitation?token=abc&x=1"));

        Assert.Contains("href=\"https://portal.example.com/accept-invitation?token=abc&amp;x=1\"", email.Html);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("relative/path")]
    [InlineData("ftp://files.example.com")]
    public async Task Button_RejectsLinksThatAreNotAbsoluteHttp(string link)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Renderer.RenderAsync(Invitation(link: link)));
    }

    [Fact]
    public async Task PasswordReset_HasTheLinkAndItsLifetime()
    {
        var email = await Renderer.RenderAsync(new PasswordResetEmail("Ayesha", "https://portal.example.com/reset-password?token=abc", 60));

        Assert.Equal("Reset your Billing admin password", email.Subject);
        Assert.Contains("href=\"https://portal.example.com/reset-password?token=abc\"", email.Html);
        Assert.Contains("expires in 60 minutes", email.Html);
    }

    [Fact]
    public async Task PasswordChanged_SaysWhen_AndLinksToForgotPassword()
    {
        var email = await Renderer.RenderAsync(new PasswordChangedEmail(
            "Ayesha", new DateTime(2026, 12, 6, 9, 5, 0, DateTimeKind.Utc), "https://portal.example.com/forgot-password"));

        Assert.Equal("Your Billing admin password was changed", email.Subject);
        Assert.Contains("6 December 2026 at 09:05 UTC", email.Html);
        Assert.Contains("href=\"https://portal.example.com/forgot-password\"", email.Html);
    }

    [Fact]
    public async Task PasswordResetLockedAndInvited_HaveNoLink()
    {
        var locked = await Renderer.RenderAsync(new PasswordResetLockedEmail("Ayesha"));
        var invited = await Renderer.RenderAsync(new PasswordResetInvitedEmail("Ayesha"));

        Assert.Equal("Your Billing admin account is locked", locked.Subject);
        Assert.Equal("Finish setting up your Billing admin account", invited.Subject);
        Assert.DoesNotContain("href=", locked.Html);
        Assert.DoesNotContain("href=", invited.Html);
    }

    private sealed record UnknownEmail : IEmailModel;

    [Fact]
    public async Task Render_WithoutATemplate_SaysWhichOneIsMissing()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Renderer.RenderAsync(new UnknownEmail()));

        Assert.Contains("UnknownEmail", error.Message);
    }
}
