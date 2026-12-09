using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.WebApi.Seeders;

public static class CountriesSeeder
{
    public static void SeedCountries(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        SeedCountries(Countries.All(), context);
    }

    private static void SeedCountries(Country[] countries, AppDbContext context)
    {
        context.Database.Migrate();

        var existingByCode = context.Countries.ToDictionary(country => country.Code, StringComparer.OrdinalIgnoreCase);
        var hasChanges = false;

        foreach (var source in countries)
        {
            if (!existingByCode.TryGetValue(source.Code, out var row))
            {
                context.Countries.Add(source);
                hasChanges = true;
                continue;
            }

            if (row.Name != source.Name)
            {
                row.Name = source.Name;
                hasChanges = true;
            }
        }

        if (hasChanges)
            context.SaveChanges();
    }
}
