# Gateways and countries

Both lists are written when the API process starts. `DatabaseSeeder.Seed()` calls `SeedBillingGateways()` and then `SeedCountries()`. `Program.cs` calls `app.Seed()`. Each seeder calls `Database.Migrate()` before it upserts, so a restart applies a new migration and refreshes these rows.

## Gateways

The source list is `BillingGateways.GatewaySet()` in `Backend/Core/Domain/Entities/Billing/BillingGateways.cs`. The seeder is `Backend/WebApi/Seeders/BillingGatewaysSeeder.cs`. Rows go into `BillingGateways`. `Code` is unique.

| Code | Name | Flags |
|---|---|---|
| `cash` | Cash | `IsCash` true. No seats, not a merchant of record, no subscriptions. |
| `polar` | Polar | Seats, merchant of record, and subscriptions. |
| `stripe` | Stripe | Seats, merchant of record, and subscriptions. |

Matching is by `Code`, ignoring case.

- A code that is not in the table is inserted. The database assigns `Id`.
- A code that is already there is updated when the name or any flag differs: `Name`, `SupportsSeats`, `IsMerchantOfRecord`, `SupportsSubscriptions`, `IsCash`, `IsActive`.
- A row whose code is no longer in `GatewaySet()` is not deleted. `IsActive` is set to false.

This seeder does not attach a gateway to a region or a plan price. A region link is a `BillingRegionGateway` row, saved from the admin region screen. A plan price uses cash only when that price is linked to the cash gateway.

## Countries

Two different tables use the word country.

`Countries` is the ISO catalog. The source is `Countries.All()` in `Backend/Core/Domain/Entities/Countries.cs`. The seeder is `Backend/WebApi/Seeders/CountriesSeeder.cs`. `Code` is the primary key, max length 2. `Name` is max length 100. The catalog has 249 codes.

- A code that is not in the table is inserted with that code and name.
- A code that is already there is updated when the name differs.
- A country already stored and missing from the catalog is left in place. The seeder does not delete it and does not deactivate it.

`BillingCountry` is not filled from this catalog. An admin assigns a country to a billing region, and that creates the row.

| Field | Meaning |
|---|---|
| `Id` | The billing-country row. |
| `BillingRegionId` | The region this country is sold in. |
| `Code` | The two-letter code typed on the assignment. |
| `Name` | The name stored on the assignment. |
| `CountryCode` | The catalog key. Empty until it matches `Countries.Code`. |
| `IsActive` | The assignment can be turned off without deleting the catalog row. |

After the catalog is saved, `LinkBillingCountries` loads billing countries whose `CountryCode` is still empty. When `BillingCountry.Code` matches a catalog code, it sets `CountryCode`. A code with no match is left empty and a warning is logged with the billing country id, code, and name.

## Where the code sits

| Piece | Path |
|---|---|
| Gateway list | `Backend/Core/Domain/Entities/Billing/BillingGateways.cs` |
| Gateway row | `Backend/Core/Domain/Entities/Billing/BillingGateway.cs` |
| Gateway seeder | `Backend/WebApi/Seeders/BillingGatewaysSeeder.cs` |
| Country catalog | `Backend/Core/Domain/Entities/Countries.cs` |
| Country row | `Backend/Core/Domain/Entities/Country.cs` |
| Country seeder | `Backend/WebApi/Seeders/CountriesSeeder.cs` |
| Region assignment | `Backend/Core/Domain/Entities/Billing/BillingCountry.cs` |
| Startup calls | `Backend/WebApi/Extensions/DatabaseSeeder.cs` |
