using Application.Bases;
using Application.Bases.Models;

namespace Application.Experiments.ExperimentMetrics;

public class GetExperimentMetricList : IRequest<PagedResult<ExperimentMetricVm>>
{
    public Guid EnvId { get; set; }

    public ExperimentMetricFilter Filter { get; set; }
}

public class GetExperimentMetricsHandler(IExperimentMetricService metricService, IExperimentService experimentService)
    : IRequestHandler<GetExperimentMetricList, PagedResult<ExperimentMetricVm>>
{
    public async ValueTask<PagedResult<ExperimentMetricVm>> Handle(
        GetExperimentMetricList request,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid> referencedIds = [];
        if (!string.IsNullOrWhiteSpace(request.Filter.SearchText))
        {
            var experimentsMatchingSearch = await experimentService.GetExperimentsWithRunsAsync(
                request.EnvId,
                request.Filter.SearchText);
            referencedIds = experimentsMatchingSearch
                .SelectMany(ExperimentMetricReadModel.GetReferencedIds)
                .Distinct()
                .ToArray();
        }

        var metrics = await metricService.GetListAsync(request.EnvId, request.Filter, referencedIds);
        var result = metrics.Select(metric => new ExperimentMetricVm(metric));
        if (metrics.Items.Count == 0)
        {
            return result;
        }

        var experimentsWithRuns = await experimentService.GetExperimentsWithRunsAsync(request.EnvId);

        foreach (var metric in metrics.Items)
        {
            var vm = result.Items.First(x => x.Id == metric.Id);
            vm.ExperimentUsage = experimentsWithRuns
                .Select(experimentWithRuns => ExperimentMetricReadModel.Build(metric, experimentWithRuns))
                .Where(x => x != null)
                .OrderBy(x => x.ExperimentName)
                .ThenBy(x => x.ExperimentId)
                .ToArray();
        }

        return result;
    }
}
