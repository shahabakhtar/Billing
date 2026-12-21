using Newtonsoft.Json;

namespace Billing.WebApi.ApiHelpers;

public class ApiResponseObject
{
    public ApiResponseObject(HttpRequest request) : this(request, true) { }

    public ApiResponseObject(HttpRequest request, bool success)
    {
        Success = success;
    }

    public ApiResponseObject(object? data, HttpRequest request, bool success = true) : this(request, success)
    {
        if (data == null) return;
        try
        {
            JsonConvert.SerializeObject(data);
            Data = data;
        }
        catch (JsonSerializationException e)
        {
            Data = (data is IEnumerable<object> && !(data is string)) ? Array.Empty<object>() : null;
            Errors.Add(new ErrorObject(e.Message, "JSON serialization error"));
            Success = false;
        }
    }

    public ApiResponseObject(List<ErrorObject> errors, HttpRequest request) : this(null, request, errors.Count == 0)
    {
        Errors = errors;
        if (Errors.Count == 1)
        {
            Data = errors.FirstOrDefault();
        }
    }

    public ApiResponseObject(ErrorObject error, HttpRequest request) : this(null, request, false)
    {
        Data = error;
        Errors = [error];
    }

    public object? Data { get; set; }
    public bool Success { get; set; }
    public bool Serialized { get; set; } = false;
    private string Class = "ApiResponse";
    public string ResponseClass { get => Class; set { Class = value; } }
    public List<ErrorObject> Errors { get; set; } = new List<ErrorObject>();
}

public class ErrorObject
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool ShowToast { get; set; } = true;
    public string Type { get; set; } = string.Empty;
    public object? Key { get; set; }

    public ErrorObject() { }

    public ErrorObject(string message, string title = "Action Failed", string type = "Exception", bool showToast = true, object? key = null)
    {
        Title = title;
        Message = message;
        ShowToast = showToast;
        Type = type;
        Key = key;
    }
}
