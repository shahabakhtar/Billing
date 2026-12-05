namespace Billing.Application.Exceptions;

public class AuthException : ApplicationException
{
    public string Kind { get; } = "AuthException";
    public string Error { get; }
    public string Title { get; }

    public AuthException(string error, string title = "An error occurred") : base(error)
    {
        Error = error;
        Title = title;
    }
}
