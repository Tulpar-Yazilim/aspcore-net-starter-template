using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Core.Utilities;

public class PageRequest
{
    public const int MaxPageSize = 100;

    [FromQuery(Name = "pageNumber")] public int PageNumber { get; set; } = 1;
    [FromQuery(Name = "pageSize")] public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount)
{
    public int TotalPages => (TotalCount + PageSize - 1) / PageSize;
}

public static class PagingExtensions
{
    /// <summary>Runs an ordered query for one page. Out-of-range values are clamped, not rejected.</summary>
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IOrderedQueryable<T> query, PageRequest page,
        CancellationToken cancellationToken)
    {
        var size = Math.Clamp(page.PageSize, 1, PageRequest.MaxPageSize);
        var number = Math.Clamp(page.PageNumber, 1, int.MaxValue / PageRequest.MaxPageSize);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((number - 1) * size).Take(size).ToListAsync(cancellationToken);
        return new PagedResult<T>(items, number, size, total);
    }

    public static PagedResult<TOut> Map<TIn, TOut>(this PagedResult<TIn> page, Func<TIn, TOut> map) =>
        new(page.Items.Select(map).ToList(), page.PageNumber, page.PageSize, page.TotalCount);
}
