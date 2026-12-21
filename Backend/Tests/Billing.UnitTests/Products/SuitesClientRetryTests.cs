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

    // A sync is a round trip: Company Suits calls billing back before it answers, which can take several seconds.
    [Fact]
    public async Task ASlowSync_IsWaitedFor_AndSentOnlyOnce()
    {
        var suites = new FakeSuites(HttpStatusCode.OK) { Delay = TimeSpan.FromSeconds(5) };

        await Client(suites).SyncAsync("organization");

        Assert.Equal(1, suites.Calls);
    }

    [Fact]
    public async Task ASyncThatCantReachSuites_IsRetried()
    {
        var suites = new FakeSuites(HttpStatusCode.OK) { Unreachable = 1 };

        await Client(suites).SyncAsync("organization");

        Assert.Equal(2, suites.Calls);
    }

    [Fact]
    public async Task ASyncThatSuitesAnsweredWithAnError_IsNotRetried()
    {
        var suites = new FakeSuites(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(suites).SyncAsync("organization"));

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

    // Gives the answers in order and repeats the last one. The first Unreachable calls fail as if Suites were down.
    private sealed class FakeSuites(params HttpStatusCode[] answers) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public TimeSpan Delay { get; init; }
        public int Unreachable { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Calls <= Unreachable)
                throw new HttpRequestException("No connection could be made.");
            await Task.Delay(Delay, cancellationToken);
            var status = answers[Math.Min(Calls - Unreachable - 1, answers.Length - 1)];
            return new HttpResponseMessage(status) { Content = new StringContent(Usage, null, "application/json") };
        }
    }
}
