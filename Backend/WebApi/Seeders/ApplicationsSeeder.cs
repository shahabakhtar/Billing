using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.WebApi.Seeders;

/// <summary>
/// Adds applications and features defined in code and keeps their names and descriptions in step with it.
/// It never deletes one, and never changes whether a feature is disabled: admins own that state.
/// </summary>
public static class ApplicationsSeeder
{
    public static void SeedApplications(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        Seed(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public static void Seed(AppDbContext context)
    {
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
                || existing.SortOrder != source.SortOrder
                || existing.ParentFeatureId != source.ParentFeatureId)
            {
                existing.ApplicationId = source.ApplicationId;
                existing.ParentFeatureId = source.ParentFeatureId;
                existing.Code = source.Code;
                existing.Name = source.Name;
                existing.Description = source.Description;
                existing.Kind = source.Kind;
                existing.UnitLabel = source.UnitLabel;
                existing.IsMandatory = source.IsMandatory;
                existing.SortOrder = source.SortOrder;
                hasChanges = true;
            }
        }

        if (hasChanges)
            context.SaveChanges();
    }
}
