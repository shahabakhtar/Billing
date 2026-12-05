using Billing.Application.Config;

namespace Billing.UnitTests.Config;

public class EmailConfigurationTests
{
    [Fact]
    public void Validate_AcceptsGmailStyleSettings()
    {
        var config = new EmailConfiguration
        {
            SMTPServer = "smtp.gmail.com",
            SMTPPort = 587,
            Email = "sender@gmail.com",
            Password = "app-password",
            EnableSSL = true
        };

        Assert.Empty(config.Validate());
        Assert.Equal("sender@gmail.com", config.SenderAddress);
    }

    [Fact]
    public void Validate_AcceptsAServerWithoutAuthentication_WhenAFromAddressIsSet()
    {
        var config = new EmailConfiguration { SMTPServer = "localhost", SMTPPort = 1025, EnableSSL = false, FromEmail = "noreply@billing.local" };

        Assert.Empty(config.Validate());
    }

    [Fact]
    public void Validate_RequiresAServer()
    {
        var config = new EmailConfiguration { SMTPServer = "", FromEmail = "noreply@billing.local" };

        Assert.NotEmpty(config.Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(70000)]
    public void Validate_RejectsAnInvalidPort(int port)
    {
        var config = new EmailConfiguration { SMTPServer = "localhost", SMTPPort = port, FromEmail = "noreply@billing.local" };

        Assert.NotEmpty(config.Validate());
    }

    [Fact]
    public void Validate_RequiresASenderAddress()
    {
        var config = new EmailConfiguration { SMTPServer = "smtp.gmail.com", Email = "", FromEmail = "" };

        Assert.NotEmpty(config.Validate());
    }

    [Fact]
    public void Validate_RequiresAPassword_WhenAnAccountIsSet()
    {
        var config = new EmailConfiguration { SMTPServer = "smtp.gmail.com", Email = "sender@gmail.com", Password = "" };

        Assert.NotEmpty(config.Validate());
    }
}
