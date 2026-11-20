using Application.Bases;
using Application.Bases.Models;
using Application.Experiments;

namespace Application.Experiments.ExperimentLayers;

public class GetExperimentLayerList : IRequest<PagedResult<ExperimentLayerVm>>
{
    public Guid EnvId { get; set; }

    public ExperimentLayerFilter Filter { get; set; }
}

public class GetExperimentLayersHandler(IExperimentLayerService layerService, IExperimentService experimentService)
    : IRequestHandler<GetExperimentLayerList, PagedResult<ExperimentLayerVm>>
{
    public async ValueTask<PagedResult<ExperimentLayerVm>> Handle(
        GetExperimentLayerList request,
        CancellationToken cancellationToken)
    {
        var layers = await layerService.GetListAsync(request.EnvId, request.Filter);
        IReadOnlyCollection<ExperimentRunForLayer> runs = layers.Items.Count == 0
            ? []
            : await experimentService.GetExperimentRunsByLayersAsync(request.EnvId, layers.Items);
        var result = layers.Select(layer => new ExperimentLayerVm(layer));

        foreach (var layer in layers.Items)
        {
            var vm = result.Items.First(x => x.Id == layer.Id);
            var readModel = ExperimentLayerReadModel.Build(
                layer,
                runs.Where(x => ExperimentLayerReadModel.IsRunForLayer(x.Run, layer)));
            vm.ExperimentRuns = readModel.ExperimentRuns.ToArray();
            vm.AllocationSummary = readModel.AllocationSummary;
        }

        return result;
    }
}
