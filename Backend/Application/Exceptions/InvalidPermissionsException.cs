namespace Billing.Application.Exceptions;

public class InvalidPermissionsException : Exception
{
    public InvalidPermissionsException()
    {
    }

    public InvalidPermissionsException(string message) : base(message)
    {
    }

    public InvalidPermissionsException(string message, Exception inner) : base(message, inner)
    {
    }
}
