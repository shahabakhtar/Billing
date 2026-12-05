namespace Billing.Application.Exceptions;

public class ModelValidationException : ApplicationException
{
    public List<string> Errors { get; } = [];

    public ModelValidationException(List<string> errors)
    {
        Errors = errors;
    }

    public ModelValidationException(string error)
    {
        Errors = [error];
    }
}
