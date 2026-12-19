using System.Net;
using Billing.Application.Config;
using Billing.Infrastructure.Products;
using Microsoft.Extensions.Options;

namespace Billing.UnitTests.Products;

public class SuitesClientTests
{
    private const string OrganizationId = "0b6f2c1e-5d1a-4a52-9f6e-2f9b0a7c3d11";

    [Fact]
    public async Task ReadsTheUsage_WithASignedRequest()
    {
        HttpRequestMessage? sent = null;
        var client = Client(request =>
        {
            sent = request;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"success":true,"data":{"features":[{"featureCode":"users","used":12},{"featureCode":"projects","used":5}]}}""", null, "application/json")
            };
        });

        var usage = await client.GetUsageAsync(OrganizationId);

        Assert.Equal((12, 5), (usage["users"], usage["projects"]));
        var path = $"/api/integrations/billing/organizations/{OrganizationId}/usage";
        Assert.Equal($"https://suites.test/server{path}", sent!.RequestUri!.ToString());
        var timestamp = sent.Headers.GetValues("X-Timestamp").Single();
        Assert.Equal(SuitesClient.Sign("secret", timestamp, "GET", path, ""), sent.Headers.GetValues("X-Signature").Single());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]
    [InlineData(HttpStatusCode.OK, """{"success":true,"data":{"features":[]}}""")]
    public async Task AnAnswerWithoutUsage_IsAFailure(HttpStatusCode status, string body)
    {
        var client = Client(_ => new HttpResponseMessage(status) { Content = new StringContent(body, null, "application/json") });

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetUsageAsync(OrganizationId));
    }

    // The renewal run skips one failed organization but stops on a cancellation.
    [Fact]
    public async Task ATimeout_IsNotReportedAsACancellation()
    {
        var client = Client(_ => throw new TaskCanceledException("timeout"));

        await Assert.ThrowsAsync<TimeoutException>(() => client.GetUsageAsync(OrganizationId));
    }

    private static SuitesClient Client(Func<HttpRequestMessage, HttpResponseMessage> answer) => new(
        new HttpClient(new Handler(answer)),
        Options.Create(new SuitesConfig { BaseUrl = "https://suites.test/server/", SigningSecret = "secret" }));

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer(request));
    }
}
