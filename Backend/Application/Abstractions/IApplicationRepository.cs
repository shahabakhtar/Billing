using Billing.Application.DTO;
using Billing.Core.Domain.Entities;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Abstractions;

public interface IApplicationRepository : IGenericRepository<ProductApplication>
{
    /// <summary>The application with its features in order, and who disabled each one.</summary>
    Task<ApplicationDetailsDto?> GetDetailsAsync(Guid id, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>A tracked feature of the application, with its application, or null.</summary>
    Task<ApplicationFeature?> GetFeatureAsync(Guid applicationId, Guid featureId, CancellationToken cancellationToken = default);

    /// <summary>Saves the changed feature and its history entry together.</summary>
    Task SaveFeatureChangeAsync(ApplicationFeatureHistory entry, CancellationToken cancellationToken = default);

    /// <summary>Every change to the feature, newest first, with who made it.</summary>
    Task<List<ApplicationFeatureHistoryDto>> GetFeatureHistoryAsync(Guid featureId, CancellationToken cancellationToken = default);

    /// <summary>Enables every feature whose end time has passed, each with an automatic history entry. Returns how many.</summary>
    Task<int> EnableExpiredFeaturesAsync(DateTime now, CancellationToken cancellationToken = default);
}
