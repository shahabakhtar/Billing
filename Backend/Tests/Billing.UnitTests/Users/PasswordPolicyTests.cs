using Billing.Application.Common;

namespace Billing.UnitTests.Users;

public class PasswordPolicyTests
{
    private const string Email = "ayesha.raza@example.com";

    [Theory]
    [InlineData("Teal-Harbour-42")]
    [InlineData("correct horse battery staple")]
    [InlineData("abcdefgh1")]
    public void AcceptsAReasonablePassword(string password)
        => Assert.Null(PasswordPolicy.Problem(password, Email));

    [Theory]
    [InlineData(null, "Use at least 8 characters.")]
    [InlineData("1234567", "Use at least 8 characters.")]
    [InlineData("          ", "Use letters, numbers or symbols, not only spaces.")]
    [InlineData("PASSWORD123", "This password is too common. Choose one that's harder to guess.")]
    [InlineData("qwerty123", "This password is too common. Choose one that's harder to guess.")]
    [InlineData("AYESHA.RAZA@example.com", "Don't use your email in your password.")]
    [InlineData("my-ayesha.raza-pw", "Don't use your email in your password.")]
    public void RejectsAWeakPassword(string? password, string message)
        => Assert.Equal(message, PasswordPolicy.Problem(password, Email));

    [Fact]
    public void RejectsAPasswordLongerThan128()
        => Assert.Equal("Use at most 128 characters.", PasswordPolicy.Problem(new string('x', 129), Email));

    [Fact]
    public void IgnoresAShortEmailName_SoCommonLettersAreNotBanned()
        => Assert.Null(PasswordPolicy.Problem("abc-river-stone", "abc@example.com"));
}
