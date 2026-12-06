using Billing.Core.Domain.Entities;

namespace Billing.UnitTests.Users;

public class AvatarColorsTests
{
    [Fact]
    public void For_PicksAPaletteColour_TheSameEveryTime()
    {
        var id = Guid.NewGuid();

        Assert.Contains(AvatarColors.For(id), AvatarColors.All);
        Assert.Equal(AvatarColors.For(id), AvatarColors.For(id));
    }

    [Fact]
    public void For_SpreadsAdminsAcrossThePalette()
    {
        var used = Enumerable.Range(0, 200).Select(_ => AvatarColors.For(Guid.NewGuid())).Distinct().Count();

        Assert.Equal(AvatarColors.All.Count, used);
    }

    [Theory]
    [InlineData("#2563eb", true)]
    [InlineData("#2563EB", true)]
    [InlineData("#FF0000", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsAllowed_AcceptsOnlyThePalette(string? color, bool allowed)
        => Assert.Equal(allowed, AvatarColors.IsAllowed(color));
}
