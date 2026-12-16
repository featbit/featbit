using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetric : IRequest<bool>
{
    public Guid Id { get; set; }
}

public class DeleteMetricHandler(IMetricService service) : IRequestHandler<DeleteMetric, bool>
{
    public async ValueTask<bool> Handle(DeleteMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.Id);

        await service.DeleteWithVersionsAsync(metric.Id);

        return true;
    }
}
