using Billing.Application.Emails;

namespace Billing.UnitTests.Emails;

public class EmailLayoutTests
{
    [Fact]
    public void Text_EscapesHtmlSoAUserCannotInjectMarkup()
    {
        var escaped = EmailLayout.Text("<script>alert('x')</script> & Co");

        Assert.DoesNotContain("<script>", escaped);
        Assert.Contains("&lt;script&gt;", escaped);
        Assert.Contains("&amp; Co", escaped);
    }

    [Fact]
    public void Render_EscapesTheTitleAndPreheader_ButKeepsTheTrustedBody()
    {
        var html = EmailLayout.Render("<b>Title</b>", "<i>Preview</i>", "<p>Body</p>");

        Assert.Contains("&lt;b&gt;Title&lt;/b&gt;", html);
        Assert.Contains("&lt;i&gt;Preview&lt;/i&gt;", html);
        Assert.Contains("<p>Body</p>", html);
    }

    [Fact]
    public void Button_LinksToTheUrl_AndEscapesTheLabel()
    {
        var html = EmailLayout.Button("Set <password>", "https://billing.example.com/set-password?token=abc&x=1");

        Assert.Contains("href=\"https://billing.example.com/set-password?token=abc&amp;x=1\"", html);
        Assert.Contains("Set &lt;password&gt;", html);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative/path")]
    [InlineData("ftp://files.example.com")]
    public void Button_RejectsLinksThatAreNotAbsoluteHttp(string url)
    {
        Assert.Throws<ArgumentException>(() => EmailLayout.Button("Open", url));
    }
}
