# Billing API

.NET 9, ASP.NET Core, EF Core 9, PostgreSQL. Layers: `Core` → `Application` → `Infrastructure` → `WebApi`.

## Run locally

Requires a PostgreSQL server on `localhost:5432` (user `postgres`, password `admin`), or change the connection string in `WebApi/appsettings.Development.json`.

```text
cd Backend
dotnet run --project WebApi
```

The API migrates the database and seeds on startup. Local admin login: `admin@billing.local` / `Billing@360` (`POST /api/auth/admin/login`). API reference: `/scalar`.

## Tests

Docker must be running; the integration tests start their own PostgreSQL container.

```text
cd Backend
dotnet test Billing.slnx
```

## Migrations

```text
cd Backend
dotnet dotnet-ef migrations add <Name> --project Infrastructure --startup-project WebApi
```

`dotnet-ef` is a local tool pinned in `.config/dotnet-tools.json` (run `dotnet tool restore` once).

## Configuration

`appsettings.json` holds no secrets. Local values live in `appsettings.Development.json`. Every other environment must supply these, usually as environment variables (`__` separates sections). The API refuses to start when a required value is missing.

| Setting | Environment variable | Rule |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | Required |
| `Jwt:Key` | `Jwt__Key` | Required, at least 32 characters, random |
| `Jwt:Issuer` | `Jwt__Issuer` | Required (default `Billing`) |
| `Jwt:Audience` | `Jwt__Audience` | Required (default `BillingUser`) |
| `SeedAdmin:Email` | `SeedAdmin__Email` | Needed only on the first start, while no system admin exists |
| `SeedAdmin:Password` | `SeedAdmin__Password` | Same; at least 8 characters. Change it after the first login. |
| `CorsOrigins` | `CorsOrigins__0`, `CorsOrigins__1`, … | Frontend origins allowed to call the API |
