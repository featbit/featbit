using Application.Bases.Models;
using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetBindingHistory : IRequest<PagedResult<SourceBindingVm>>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
    public MetricFilter Filter { get; set; }
}

public class GetBindingHistoryValidator : AbstractValidator<GetBindingHistory>
{
    public GetBindingHistoryValidator()
    {
        RuleFor(x => x.Filter).SetValidator(new PagedRequestValidator());
    }
}

public class GetBindingHistoryHandler(IMetricSourceBindingService bindings)
    : IRequestHandler<GetBindingHistory, PagedResult<SourceBindingVm>>
{
    public async ValueTask<PagedResult<SourceBindingVm>> Handle(
        GetBindingHistory request, CancellationToken cancellationToken)
    {
        var page = await bindings.GetHistoryAsync(request.EnvId, request.MetricId, request.Filter);
        if (page.Items.Count == 0)
        {
            return new PagedResult<SourceBindingVm>(page.TotalCount, []);
        }

        // The current revision of a version on this page may be on a different page.
        var versionIds = page.Items.Select(x => x.MetricVersionId).Distinct().ToArray();
        var revisions = await bindings.GetCurrentRevisionsAsync(request.EnvId, versionIds);

        return page.Select(x => new SourceBindingVm(x, x.Revision == revisions.GetValueOrDefault(x.MetricVersionId)));
    }
}
