using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetricSource : IRequest<bool>
{
    public Guid Id { get; set; }
}

public class DeleteMetricSourceHandler(IMetricSourceService service)
    : IRequestHandler<DeleteMetricSource, bool>
{
    public async ValueTask<bool> Handle(DeleteMetricSource request, CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.Id);

        await service.DeleteOneAsync(metricSource.Id);

        return true;
    }
}
