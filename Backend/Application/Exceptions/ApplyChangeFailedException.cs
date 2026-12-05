namespace Billing.Application.Exceptions;

public class ApplyChangeFailedException : Exception
{
    public string Title { get; set; } = "Action Failed";

    public ApplyChangeFailedException()
    {
    }

    public ApplyChangeFailedException(string message) : base(message)
    {
    }

    public ApplyChangeFailedException(string message, Exception inner) : base(message, inner)
    {
    }
}
