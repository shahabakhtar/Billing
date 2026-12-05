using Billing.Application.Helpers;

namespace Billing.UnitTests.Helpers;

public class PasswordHasherTests
{
    [Fact]
    public void Verify_ReturnsTrue_ForTheHashedPassword()
    {
        var hash = PasswordHasher.Hash("Correct-Horse-9");

        Assert.True(PasswordHasher.Verify(hash, "Correct-Horse-9"));
    }

    [Fact]
    public void Verify_ReturnsFalse_ForAWrongPassword()
    {
        var hash = PasswordHasher.Hash("Correct-Horse-9");

        Assert.False(PasswordHasher.Verify(hash, "correct-horse-9"));
    }

    [Fact]
    public void Hash_UsesARandomSalt_SoTheSamePasswordHashesDifferently()
    {
        Assert.NotEqual(PasswordHasher.Hash("Same-Password-1"), PasswordHasher.Hash("Same-Password-1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-base64!")]
    [InlineData("AAAA")]
    public void Verify_ReturnsFalse_ForAMissingOrMalformedHash(string? hash)
    {
        Assert.False(PasswordHasher.Verify(hash, "any-password-1"));
    }
}
