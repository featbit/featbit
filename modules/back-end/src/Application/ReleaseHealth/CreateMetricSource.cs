using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class CreateMetricSource : MetricSourcePayload, IRequest<MetricSourceVm>
{
    public Guid EnvId { get; set; }

    public CreateMetricSource(Guid envId, MetricSourcePayload payload)
    {
        EnvId = envId;

        Name = payload.Name;
        ProviderType = payload.ProviderType;
        Settings = payload.Settings;
        Credential = payload.Credential;
    }

    public MetricSource AsMetricSource()
    {
        return new MetricSource(EnvId, Name, ProviderType, Settings, Credential);
    }
}

public class CreateMetricSourceValidator : AbstractValidator<CreateMetricSource>
{
    public CreateMetricSourceValidator()
    {
        Include(new MetricSourcePayloadValidator());
    }
}

public class CreateMetricSourceHandler(IMetricSourceService service)
    : IRequestHandler<CreateMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        CreateMetricSource request,
        CancellationToken cancellationToken)
    {
        var metricSource = request.AsMetricSource();
        await service.AddOneAsync(metricSource);

        return new MetricSourceVm(metricSource);
    }
}
