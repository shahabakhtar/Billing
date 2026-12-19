namespace Billing.IntegrationTests.Infrastructure;

/// <summary>Configuration the test host runs with. Nothing here is used outside the tests.</summary>
public static class TestSettings
{
    public const string JwtKey = "integration-tests-only-signing-key-0123456789";
    public const string JwtIssuer = "Billing.Tests";
    public const string JwtAudience = "Billing.Tests.Users";

    public const string AdminEmail = "admin@tests.local";
    public const string AdminPassword = "Tests-Admin-1";

    public const string SenderEmail = "noreply@tests.local";

    public const string AdminPortalUrl = "https://portal.tests.local";

    public const string SuitesSigningSecret = "integration-tests-only-suites-secret";
}
