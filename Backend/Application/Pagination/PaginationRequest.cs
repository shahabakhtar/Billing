namespace Billing.Application.Pagination;

public class PaginationRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? SearchTerm { get; set; }
    public Dictionary<string, object>? Filters { get; set; }
    public string[] SearchProps { get; set; } = [];
    public string SortMode { get; set; } = "asc";
    public string SortBy { get; set; } = "";

    public PaginationRequest() { }

    public PaginationRequest(PaginationRequest request)
    {
        PageNumber = request.PageNumber;
        PageSize = request.PageSize;
        SearchTerm = request.SearchTerm;
        Filters = request.Filters;
        SearchProps = request.SearchProps;
        SortMode = request.SortMode;
        SortBy = request.SortBy;
    }
}
