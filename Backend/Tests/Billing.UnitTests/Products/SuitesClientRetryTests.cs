using System.Net;
using Billing.Application.Abstractions;
using Billing.Infrastructure.Products;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.UnitTests.Products;

// Uses the same registration as the API, so the real retry settings are tested.
public class SuitesClientRetryTests
{
    private const string Usage = """{"success":true,"data":{"features":[{"featureCode":"users","used":12}]}}""";

    [Fact]
    public async Task AShortProblem_IsRetried_UntilSuitesAnswers()
    {
        var suites = new FakeSuites(HttpStatusCode.ServiceUnavailable, HttpStatusCode.BadGateway, HttpStatusCode.OK);

        var usage = await Client(suites).GetUsageAsync("organization");

        Assert.Equal(12, usage["users"]);
        Assert.Equal(3, suites.Calls);
    }

    [Fact]
    public async Task WhenSuitesStaysDown_ItGivesUpAfterTheRetries()
    {
        var suites = new FakeSuites(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(suites).GetUsageAsync("organization"));

        Assert.Equal(1 + SuitesClientRegistration.MaxRetries, suites.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task ARefusal_IsNotRetried_BecauseTheAnswerWouldBeTheSame(HttpStatusCode refusal)
    {
        var suites = new FakeSuites(refusal);

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(suites).GetUsageAsync("organization"));

        Assert.Equal(1, suites.Calls);
    }

    private static ISuitesClient Client(FakeSuites suites)
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Products:Suites:BaseUrl"] = "https://suites.test",
            ["Products:Suites:SigningSecret"] = "secret"
        }).Build();
        var services = new ServiceCollection();
        services.AddSuitesClient(settings).ConfigurePrimaryHttpMessageHandler(() => suites);
        return services.BuildServiceProvider().GetRequiredService<ISuitesClient>();
    }

    // Gives the answers in order and repeats the last one.
    private sealed class FakeSuites(params HttpStatusCode[] answers) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var status = answers[Math.Min(Calls, answers.Length - 1)];
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(Usage, null, "application/json") });
        }
    }
}
