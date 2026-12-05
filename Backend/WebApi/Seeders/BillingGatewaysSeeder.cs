using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.WebApi.Seeders;

public static class BillingGatewaysSeeder
{
    public static void SeedBillingGateways(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        SeedBillingGateways(BillingGateways.GatewaySet(), context);
    }

    private static void SeedBillingGateways(BillingGateway[] gateways, AppDbContext context)
    {
        context.Database.Migrate();

        var existing = context.BillingGateways.ToList();
        var existingByCode = existing.ToDictionary(gateway => gateway.Code, StringComparer.OrdinalIgnoreCase);
        var hasChanges = false;

        foreach (var source in gateways)
        {
            if (!existingByCode.TryGetValue(source.Code, out var row))
            {
                context.BillingGateways.Add(source);
                hasChanges = true;
                continue;
            }

            if (row.Name != source.Name
                || row.SupportsSeats != source.SupportsSeats
                || row.IsMerchantOfRecord != source.IsMerchantOfRecord
                || row.SupportsSubscriptions != source.SupportsSubscriptions
                || row.IsCash != source.IsCash
                || row.IsActive != source.IsActive)
            {
                row.Name = source.Name;
                row.SupportsSeats = source.SupportsSeats;
                row.IsMerchantOfRecord = source.IsMerchantOfRecord;
                row.SupportsSubscriptions = source.SupportsSubscriptions;
                row.IsCash = source.IsCash;
                row.IsActive = source.IsActive;
                hasChanges = true;
            }
        }

        var codesToKeep = new HashSet<string>(gateways.Select(gateway => gateway.Code), StringComparer.OrdinalIgnoreCase);
        foreach (var row in existing)
        {
            if (codesToKeep.Contains(row.Code) || !row.IsActive)
                continue;

            row.IsActive = false;
            hasChanges = true;
        }

        if (hasChanges)
            context.SaveChanges();
    }
}
