using Billing.Application.Helpers;

namespace Billing.UnitTests.Helpers;

public class PlanCodeTests
{
    [Theory]
    [InlineData("Business Plus", "BUSINESS-PLUS")]
    [InlineData("  pro+ ", "PRO")]
    [InlineData("Team (yearly) 2027", "TEAM-YEARLY-2027")]
    public void FromName_MakesTheCode(string name, string code)
        => Assert.Equal(code, PlanCode.FromName(name));

    [Fact]
    public void ANameWithNoLettersOrDigits_GetsTheFallback()
        => Assert.Equal("PLAN", PlanCode.FromName("+++"));

    [Fact]
    public void ALongName_LeavesRoomForASuffix()
        => Assert.True(PlanCode.FromName(new string('a', 80)).Length + "-999".Length <= PlanCode.MaxLength);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FromRequest_BlankMeansMakeOneFromTheName(string? code)
        => Assert.Null(PlanCode.FromRequest(code));

    [Fact]
    public void FromRequest_StoresTheTypedCodeInCapitals()
        => Assert.Equal("PRO-PLAN", PlanCode.FromRequest("  pro-plan "));
}
