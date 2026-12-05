namespace Billing.Application.Exceptions;

public class UserVisibleException : Exception
{
    public string? Key { get; set; }
    public bool ShowToast { get; set; } = true;

    public UserVisibleException()
    {
    }

    public UserVisibleException(string message, bool showToast = true, string? key = null) : base(message)
    {
        ShowToast = showToast;
        Key = key;
    }
}
