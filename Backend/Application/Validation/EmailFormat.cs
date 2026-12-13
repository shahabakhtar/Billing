namespace Billing.Application.Validation;

public static class EmailFormat
{
    public static bool IsValid(string? value)
    {
        var email = value?.Trim() ?? string.Empty;
        var at = email.IndexOf('@');
        return at > 0
            && at == email.LastIndexOf('@')
            && email.IndexOf('.', at) > at + 1
            && !email.EndsWith('.')
            && !email.Any(char.IsWhiteSpace);
    }
}
