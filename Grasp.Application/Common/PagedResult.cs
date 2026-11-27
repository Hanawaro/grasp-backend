namespace Grasp.Application.Common;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public int TotalPages => PageSize <= 0
        ? 0
        : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public sealed record PageQuery(int Page, int PageSize)
{
    public const int MaxPageSize = 100;

    public int NormalizedPage => Page < 1 ? 1 : Page;

    public int NormalizedPageSize => PageSize is < 1 or > MaxPageSize
        ? Math.Clamp(PageSize, 1, MaxPageSize)
        : PageSize;

    public int Skip => (NormalizedPage - 1) * NormalizedPageSize;
}
