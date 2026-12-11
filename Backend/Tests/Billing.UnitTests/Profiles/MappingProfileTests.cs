using AutoMapper;
using Billing.Application;

namespace Billing.UnitTests.Profiles;

public class MappingProfileTests
{
    // Every destination field must be mapped, so a renamed property fails here rather than reaching the screen empty.
    [Fact]
    public void EveryProfile_MapsEveryField()
    {
        var configuration = new MapperConfiguration(options => options.AddMaps(ApplicationAssembly.Assembly));

        configuration.AssertConfigurationIsValid();
    }
}
