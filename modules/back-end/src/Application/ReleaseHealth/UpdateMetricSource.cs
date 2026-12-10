using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateMetricSource : MetricSourcePayload, IRequest<MetricSourceVm>
{
    public Guid Id { get; set; }

    public UpdateMetricSource(Guid id, MetricSourcePayload payload)
    {
        Id = id;

        Name = payload.Name;
        ProviderType = payload.ProviderType;
    }
}

public class UpdateMetricSourceValidator : AbstractValidator<UpdateMetricSource>
{
    public UpdateMetricSourceValidator()
    {
        Include(new MetricSourcePayloadValidator());
    }
}

public class UpdateMetricSourceHandler(IMetricSourceService service)
    : IRequestHandler<UpdateMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        UpdateMetricSource request,
        CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.Id);
        metricSource.Update(request.Name, request.ProviderType);

        await service.UpdateAsync(metricSource);

        return new MetricSourceVm(metricSource);
    }
}
