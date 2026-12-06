namespace Billing.Application.Exceptions;

/// <summary>The caller is signed in but may not do this. Returned as 403.</summary>
public class ForbiddenException : ApplicationException
{
    public const string DefaultMessage = "You don't have permission to do this.";

    public ForbiddenException(string message = DefaultMessage) : base(message)
    {
    }
}
