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

    public MetricSource AsMetricSource(string protectedCredential)
    {
        return new MetricSource(EnvId, Name, ProviderType, Settings, protectedCredential);
    }
}

public class CreateMetricSourceValidator : AbstractValidator<CreateMetricSource>
{
    public CreateMetricSourceValidator()
    {
        Include(new MetricSourcePayloadValidator());
    }
}

public class CreateMetricSourceHandler(IMetricSourceService service, ICredentialProtector protector)
    : IRequestHandler<CreateMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        CreateMetricSource request,
        CancellationToken cancellationToken)
    {
        var credential = request.Credential == null
            ? null
            : protector.Protect(request.EnvId, request.Credential);

        var metricSource = request.AsMetricSource(credential);
        await service.AddOneAsync(metricSource);

        return new MetricSourceVm(metricSource);
    }
}