using Billing.Application.Helpers;

namespace Billing.UnitTests.Helpers;

public class RegionCodeTests
{
    [Theory]
    [InlineData("Gulf", "GULF")]
    [InlineData("  Rest of world  ", "REST-OF-WORLD")]
    [InlineData("Asia / Pacific", "ASIA-PACIFIC")]
    [InlineData("EU 2027", "EU-2027")]
    [InlineData("-Gulf-", "GULF")]
    [InlineData("Côte d'Ivoire", "C-TE-D-IVOIRE")]
    public void FromName_UppercasesAndJoinsWordsWithHyphens(string name, string code)
        => Assert.Equal(code, RegionCode.FromName(name));

    [Theory]
    [InlineData("الخليج")]
    [InlineData("!!!")]
    public void FromName_WithNoLatinLettersOrDigits_FallsBackToRegion(string name)
        => Assert.Equal("REGION", RegionCode.FromName(name));

    [Fact]
    public void FromName_LeavesRoomForASuffix()
    {
        var code = RegionCode.FromName("Middle East and North Africa");

        Assert.Equal("MIDDLE-EAST-AND", code);
        Assert.True(code.Length + "-999".Length <= RegionCode.MaxLength);
    }

    [Fact]
    public void FirstFree_ReturnsTheBase_WhenItIsFree()
        => Assert.Equal("GULF", RegionCode.FirstFree("GULF", ["GULF-STATES"]));

    [Fact]
    public void FirstFree_TakesTheLowestFreeSuffix()
        => Assert.Equal("GULF-3", RegionCode.FirstFree("GULF", ["gulf", "GULF-2", "GULF-4"]));
}
