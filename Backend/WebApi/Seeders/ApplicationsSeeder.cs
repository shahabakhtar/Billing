using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.WebApi.Seeders;

public static class ApplicationsSeeder
{
    public static void SeedApplications(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        SeedApplications(Applications.ApplicationSet(), context);
        SeedFeatures(ApplicationFeatures.FeatureSet(), context);
    }

    private static void SeedApplications(ProductApplication[] applications, AppDbContext context)
    {
        context.Database.Migrate();

        var existingIds = new HashSet<Guid>(context.Applications.Select(application => application.Id));
        var newApplications = applications.Where(application => !existingIds.Contains(application.Id)).ToList();

        if (newApplications.Count > 0)
        {
            context.Applications.AddRange(newApplications);
            context.SaveChanges();
        }

        var applicationsById = applications.ToDictionary(application => application.Id);
        var existingApplications = context.Applications.ToList();
        var hasChanges = false;

        foreach (var existing in existingApplications)
        {
            if (!applicationsById.TryGetValue(existing.Id, out var source))
                continue;

            if (existing.Code != source.Code
                || existing.Name != source.Name
                || existing.Description != source.Description
                || existing.IsActive != source.IsActive
                || existing.SortOrder != source.SortOrder)
            {
                existing.Code = source.Code;
                existing.Name = source.Name;
                existing.Description = source.Description;
                existing.IsActive = source.IsActive;
                existing.SortOrder = source.SortOrder;
                hasChanges = true;
            }
        }

        if (hasChanges)
            context.SaveChanges();

        var idsToKeep = new HashSet<Guid>(applications.Select(application => application.Id));
        var applicationsToDelete = context.Applications.Where(application => !idsToKeep.Contains(application.Id)).ToList();

        if (applicationsToDelete.Count > 0)
        {
            context.Applications.RemoveRange(applicationsToDelete);
            context.SaveChanges();
        }
    }

    private static void SeedFeatures(ApplicationFeature[] features, AppDbContext context)
    {
        var existingIds = new HashSet<Guid>(context.ApplicationFeatures.Select(feature => feature.Id));
        var newFeatures = features.Where(feature => !existingIds.Contains(feature.Id)).ToList();

        if (newFeatures.Count > 0)
        {
            context.ApplicationFeatures.AddRange(newFeatures);
            context.SaveChanges();
        }

        var featuresById = features.ToDictionary(feature => feature.Id);
        var existingFeatures = context.ApplicationFeatures.ToList();
        var hasChanges = false;

        foreach (var existing in existingFeatures)
        {
            if (!featuresById.TryGetValue(existing.Id, out var source))
                continue;

            if (existing.ApplicationId != source.ApplicationId
                || existing.Code != source.Code
                || existing.Name != source.Name
                || existing.Description != source.Description
                || existing.Kind != source.Kind
                || existing.UnitLabel != source.UnitLabel
                || existing.IsMandatory != source.IsMandatory
                || existing.IsActive != source.IsActive
                || existing.SortOrder != source.SortOrder)
            {
                existing.ApplicationId = source.ApplicationId;
                existing.Code = source.Code;
                existing.Name = source.Name;
                existing.Description = source.Description;
                existing.Kind = source.Kind;
                existing.UnitLabel = source.UnitLabel;
                existing.IsMandatory = source.IsMandatory;
                existing.IsActive = source.IsActive;
                existing.SortOrder = source.SortOrder;
                hasChanges = true;
            }
        }

        if (hasChanges)
            context.SaveChanges();

        var idsToKeep = new HashSet<Guid>(features.Select(feature => feature.Id));
        var featuresToDelete = context.ApplicationFeatures.Where(feature => !idsToKeep.Contains(feature.Id)).ToList();

        if (featuresToDelete.Count > 0)
        {
            context.ApplicationFeatures.RemoveRange(featuresToDelete);
            context.SaveChanges();
        }
    }
}
