using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Serilog;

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

        LinkBillingCountries(context);
    }

    private static void LinkBillingCountries(AppDbContext context)
    {
        var pending = context.BillingCountries
            .Where(country => country.CountryCode == null || country.CountryCode == "")
            .ToList();

        if (pending.Count == 0)
            return;

        var catalog = context.Countries.ToDictionary(country => country.Code, StringComparer.OrdinalIgnoreCase);
        var hasChanges = false;

        foreach (var billingCountry in pending)
        {
            if (catalog.TryGetValue(billingCountry.Code, out var country))
            {
                billingCountry.CountryCode = country.Code;
                hasChanges = true;
                continue;
            }

            Log.Warning(
                "Billing country {BillingCountryId} code {Code} name {Name} did not match a catalog country",
                billingCountry.Id,
                billingCountry.Code,
                billingCountry.Name);
        }

        if (hasChanges)
            context.SaveChanges();
    }
}
