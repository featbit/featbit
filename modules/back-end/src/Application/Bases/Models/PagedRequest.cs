namespace Application.Bases.Models;

public class PagedRequest
{
    /// <summary>
    /// The index of the page to be returned. Default is 0.
    /// </summary>
    public int PageIndex { get; set; } = 0;

    /// <summary>
    /// The size of the page to be returned. Default is 10.
    /// </summary>
    public int PageSize { get; set; } = 10;
}

public class PagedRequestValidator : AbstractValidator<PagedRequest>
{
    public PagedRequestValidator()
    {
        RuleFor(x => x.PageIndex)
            .GreaterThanOrEqualTo(0).WithErrorCode(ErrorCodes.Invalid("pageIndex"));

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100).WithErrorCode(ErrorCodes.Invalid("pageSize"));

        // The number of rows to skip must fit in an int.
        RuleFor(x => x)
            .Must(filter => (long)filter.PageIndex * filter.PageSize <= int.MaxValue)
            .WithErrorCode(ErrorCodes.Invalid("pageIndex"));
    }
}
