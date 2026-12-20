# Billing API

.NET 9, ASP.NET Core, EF Core 9, PostgreSQL. Layers: `Core` → `Application` → `Infrastructure` → `WebApi`.

## Run locally

Requires a PostgreSQL server on `localhost:5432` (user `postgres`, password `admin`), or change the connection string in `WebApi/appsettings.Development.json`.

```text
cd Backend
dotnet run --project WebApi
```

The API migrates the database and seeds on startup. Local admin login: `admin@billing.local` / `Billing@360` (`POST /api/auth/admin/login`). API reference: `/scalar`.

### Email

Emails are written to the `EmailOutbox` table in the same transaction as the change that causes them; a background worker sends them (3 attempts, back-off 1 min, 2 min). Locally they go to Mailpit, which catches everything and sends nothing:

```text
cd Backend
docker compose up -d mailpit
```

Read the caught emails at http://localhost:8025.

To send real email from your machine instead, keep the SMTP account in user secrets (never in a JSON file):

```text
cd Backend
dotnet user-secrets set "EmailConfiguration:SMTPServer" "smtp.gmail.com" --project WebApi
dotnet user-secrets set "EmailConfiguration:SMTPPort" "587" --project WebApi
dotnet user-secrets set "EmailConfiguration:EnableSSL" "true" --project WebApi
dotnet user-secrets set "EmailConfiguration:Email" "<account>" --project WebApi
dotnet user-secrets set "EmailConfiguration:Password" "<app password>" --project WebApi
```

`dotnet user-secrets clear --project WebApi` goes back to Mailpit.

## Tests

Docker must be running; the integration tests start their own PostgreSQL and Mailpit containers.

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
| `EmailConfiguration:SMTPServer` / `SMTPPort` / `EnableSSL` | `EmailConfiguration__SMTPServer`, … | Required (defaults: `smtp.gmail.com`, `587`, `true`). Port 587 uses STARTTLS, 465 uses SSL. |
| `EmailConfiguration:Email` | `EmailConfiguration__Email` | SMTP login account; also the sender when `FromEmail` is empty |
| `EmailConfiguration:Password` | `EmailConfiguration__Password` | Required when `Email` is set. Secret: environment variable only. |
| `EmailConfiguration:FromEmail` / `FromName` | `EmailConfiguration__FromEmail`, … | Optional sender address and display name |
| `EmailOutbox:Enabled` | `EmailOutbox__Enabled` | `false` stops this instance from sending (emails still queue) |
| `FileStorage:Type` | `FileStorage__Type` | Where new attachments go: `LocalStorage` (default) or `S3` |
| `FileStorage:LocalStorage:UploadPath` | `FileStorage__LocalStorage__UploadPath` | Empty means `wwwroot/UploadedFiles` under the API. Set it to a folder that survives deployments and is backed up. |
| `FileStorage:S3:BucketName` / `Region` | `FileStorage__S3__BucketName`, … | Required when the type is `S3`. Keep the bucket private. |
| AWS credentials | `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` | Not in settings files: the server role, AWS profile or these variables. Needs get, put and delete on the bucket. |
| `Products:Suites:BaseUrl` / `SigningSecret` | `Products__Suites__BaseUrl`, … | Required. The absolute address of Company Suits, and the secret it has in `Billing:SigningSecret`. |
| `RateLimiting:SignInPerMinute` / `PublicPaymentPerMinute` | `RateLimiting__SignInPerMinute`, … | Requests per minute from one IP address (defaults 20 and 30) |
| `CorsOrigins` | `CorsOrigins__0`, `CorsOrigins__1`, … | Frontend origins allowed to call the API |
