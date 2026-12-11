namespace Billing.Application.Exceptions;

public class ModelValidationException : ApplicationException
{
    public List<string> Errors { get; } = [];

    // Same order as Errors; null where an error has no key.
    public List<string?> Keys { get; } = [];

    public ModelValidationException(List<string> errors)
    {
        Errors = errors;
    }

    public ModelValidationException(string error)
    {
        Errors = [error];
    }

    public ModelValidationException(IEnumerable<(string Key, string Message)> errors)
    {
        foreach (var (key, message) in errors)
        {
            Errors.Add(message);
            Keys.Add(key);
        }
    }
}
