using Billing.Application.Config;

namespace Billing.UnitTests.Config;

public class JwtConfigTests
{
    private static JwtConfig Valid() => new()
    {
        Key = new string('k', JwtConfig.MinimumKeyBytes),
        Issuer = "Billing",
        Audience = "BillingUser"
    };

    [Fact]
    public void Validate_AcceptsAComplete32CharacterConfiguration()
    {
        Assert.Empty(Valid().Validate());
    }

    [Fact]
    public void Validate_RejectsAKeyShorterThan32Characters()
    {
        var config = Valid();
        config.Key = new string('k', JwtConfig.MinimumKeyBytes - 1);

        Assert.Single(config.Validate());
    }

    [Theory]
    [InlineData("", "BillingUser")]
    [InlineData("Billing", "")]
    [InlineData(" ", " ")]
    public void Validate_RequiresIssuerAndAudience(string issuer, string audience)
    {
        var config = Valid();
        config.Issuer = issuer;
        config.Audience = audience;

        Assert.NotEmpty(config.Validate());
    }
}

public class SeedAdminConfigTests
{
    [Fact]
    public void Validate_AcceptsAnEmailAndAnEightCharacterPassword()
    {
        var config = new SeedAdminConfig { Email = "admin@billing.local", Password = "12345678" };

        Assert.Empty(config.Validate());
    }

    [Theory]
    [InlineData("", "Valid-Pass-1")]
    [InlineData("not-an-email", "Valid-Pass-1")]
    [InlineData("admin@billing.local", "")]
    [InlineData("admin@billing.local", "1234567")]
    public void Validate_RejectsAMissingEmailOrAShortPassword(string email, string password)
    {
        var config = new SeedAdminConfig { Email = email, Password = password };

        Assert.NotEmpty(config.Validate());
    }
}
