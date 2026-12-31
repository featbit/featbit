using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetric : IRequest<bool>
{
    public Guid ProjectId { get; set; }
    public Guid Id { get; set; }
}

public class DeleteMetricHandler(IMetricService service) : IRequestHandler<DeleteMetric, bool>
{
    public async ValueTask<bool> Handle(DeleteMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.ProjectId, request.Id);

        await service.DeleteOneAsync(metric.Id);

        return true;
    }
}
