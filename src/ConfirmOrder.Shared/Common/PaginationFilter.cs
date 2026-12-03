namespace ConfirmOrder.Shared.Common;

/// <summary>
/// Standardized pagination and search parameter object with unified constants and clamping.
/// </summary>
public class PaginationFilter
{
    public const int DefaultPageNumber = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;

    private int _page = DefaultPageNumber;
    private int _pageSize = DefaultPageSize;

    public int Page
    {
        get => _page;
        set => _page = value < 1 ? DefaultPageNumber : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value < 1 ? DefaultPageSize : (value > MaxPageSize ? MaxPageSize : value);
    }

    public string? Search { get; set; }
}
