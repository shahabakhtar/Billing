using System.Globalization;
using Billing.Application.Emails;

namespace Billing.Infrastructure.Emails.Templates.PlanChange;

/// <summary>Small texts shared by the plan change templates.</summary>
internal static class PlanChangeText
{
    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    public static string Contact(WelcomeEmailCompany company)
    {
        var ways = new[] { company.Email, company.PhoneNumber }.Where(value => !string.IsNullOrWhiteSpace(value)).ToList();
        return ways.Count == 0 ? "" : $"Contact us at {string.Join(" or ", ways)} for payment details.";
    }

    public static string Footer(WelcomeEmailCompany company)
        => string.Join(" · ", new[] { company.Name, company.Address }.Where(value => !string.IsNullOrWhiteSpace(value)));
}
