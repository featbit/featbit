using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetric : IRequest<bool>
{
    public Guid Id { get; set; }
}

public class DeleteMetricHandler(IMetricService service, ISourceBindingService bindingService)
    : IRequestHandler<DeleteMetric, bool>
{
    public async ValueTask<bool> Handle(DeleteMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.Id);

        if (await bindingService.AnyAsync(x => x.MetricId == metric.Id))
        {
            throw new BusinessException(ErrorCodes.MetricIsBeingUsed);
        }

        await service.DeleteWithVersionsAsync(metric.Id);

        return true;
    }
}
