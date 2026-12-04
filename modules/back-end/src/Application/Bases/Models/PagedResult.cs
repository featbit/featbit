namespace Application.Bases.Models;

/// <summary>
/// Represents a paged result of items.
/// </summary>
/// <typeparam name="TValue">The type of the items.</typeparam>
public class PagedResult<TValue>
{
    /// <summary>
    /// The total count of items.
    /// </summary>
    public long TotalCount { get; set; }

    /// <summary>
    /// The items in the current page.
    /// </summary>
    public IReadOnlyList<TValue> Items { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="PagedResult{TValue}"/> class.
    /// </summary>
    /// <param name="totalCount">The total count of items.</param>
    /// <param name="items">The items in the current page.</param>
    public PagedResult(long totalCount, IReadOnlyList<TValue> items)
    {
        TotalCount = totalCount;
        Items = items;
    }

    /// <summary>
    /// Projects the items in the current page to a new type.
    /// </summary>
    /// <param name="selector">A transform function to apply to each item.</param>
    /// <typeparam name="TResult">The type of the value returned by selector.</typeparam>
    /// <returns>A new <see cref="PagedResult{TResult}"/> with the transformed items.</returns>
    public PagedResult<TResult> Select<TResult>(Func<TValue, TResult> selector)
    {
        if (Items == null)
        {
            return new PagedResult<TResult>(TotalCount, []);
        }

        var items = Items.Select(item => item is null ? default : selector(item)).ToArray();
        return new PagedResult<TResult>(TotalCount, items);
    }
}
