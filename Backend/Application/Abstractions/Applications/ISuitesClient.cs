namespace Billing.Application.Abstractions;

public interface ISuitesClient
{
    /// <summary>How much of each counted feature the organization uses now, by feature code. Throws when Suites does not answer.</summary>
    /// <param name="suitesOrganizationId">The organization's id in Suites.</param>
    Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken = default);
}
