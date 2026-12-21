using Billing.Application.Config;

namespace Billing.UnitTests.Config;

public class SuitesConfigTests
{
    [Theory]
    [InlineData("https://suites.example.com", "secret", true)]
    [InlineData("http://localhost:5064", "secret", true)]
    [InlineData("", "secret", false)]
    [InlineData("suites.example.com", "secret", false)]
    [InlineData("https://suites.example.com", "", false)]
    public void NeedsAnAbsoluteAddressAndASecret(string baseUrl, string secret, bool expected)
        => Assert.Equal(expected, new SuitesConfig { BaseUrl = baseUrl, SigningSecret = secret }.IsValid);
}
