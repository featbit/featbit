using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetricSource : IRequest<bool>
{
    public Guid Id { get; set; }
}

public class DeleteMetricSourceHandler(IMetricSourceService service, ISourceBindingService bindingService)
    : IRequestHandler<DeleteMetricSource, bool>
{
    public async ValueTask<bool> Handle(DeleteMetricSource request, CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.Id);

        if (await bindingService.AnyAsync(x => x.MetricSourceId == metricSource.Id))
        {
            throw new BusinessException(ErrorCodes.MetricSourceIsBeingUsed);
        }

        await service.DeleteOneAsync(metricSource.Id);

        return true;
    }
}
