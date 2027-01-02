namespace VotingSystem.Shared;

public sealed class PageResult<T>
{
    public IReadOnlyList<T> Items { get; set; } = [];
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }

    public bool HasPreviousPage
    {
        get
        {
            return PageNumber > 1;
        }
    }

    public bool HasNextPage
    {
        get
        {
            return PageNumber < TotalPages;
        }
    }
}

public static class PagingExtensions
{
    public static Result<PageResult<T>> ToPageResult<T>(
        this Result<List<T>> source,
        int pageNumber,
        int pageSize)
    {
        if (!source.IsSuccess)
        {
            if (source.IsValidationError())
            {
                return Result<PageResult<T>>.ValidationError(source.Message);
            }

            if (source.IsNotFound())
            {
                return Result<PageResult<T>>.NotFound(source.Message);
            }

            return Result<PageResult<T>>.SystemError(source.Message);
        }

        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var allItems = source.Data ?? [];
        var totalCount = allItems.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        pageNumber = Math.Min(pageNumber, totalPages);

        var pagedItems = allItems
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var pageResult = new PageResult<T>
        {
            Items = pagedItems,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
        return Result<PageResult<T>>.Success(pageResult, source.Message);
    }
}
