namespace Billing.Application.Exceptions;

public class NotFoundException : ApplicationException
{
    public string Title { get; set; } = "Not Found";
    public object? Key { get; set; }
    public bool ShowToast { get; set; } = true;

    public NotFoundException(string name, object key) : base($"{name} ({key}) was not found")
    {
        Key = key;
    }

    public NotFoundException(string message, bool showToast = true, object? key = null) : base(message)
    {
        ShowToast = showToast;
        Key = key;
    }
}
