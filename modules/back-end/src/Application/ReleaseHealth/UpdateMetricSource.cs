using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateMetricSource : MetricSourcePayload, IRequest<MetricSourceVm>
{
    public Guid EnvId { get; set; }
    public Guid Id { get; set; }

    public UpdateMetricSource(Guid envId, Guid id, MetricSourcePayload payload)
    {
        EnvId = envId;
        Id = id;

        Name = payload.Name;
        ProviderType = payload.ProviderType;
        Settings = payload.Settings;
        Credential = payload.Credential;
    }
}

public class UpdateMetricSourceValidator : AbstractValidator<UpdateMetricSource>
{
    public UpdateMetricSourceValidator()
    {
        Include(new MetricSourcePayloadValidator());
    }
}

public class UpdateMetricSourceHandler(IMetricSourceService service, ICredentialProtector protector)
    : IRequestHandler<UpdateMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        UpdateMetricSource request,
        CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.EnvId, request.Id);
        var credential = request.Credential == null
            ? null
            : protector.Protect(metricSource.EnvId, request.Credential);

        var credentialChanged = metricSource.Update(
            request.Name,
            request.ProviderType,
            request.Settings,
            credential
        );

        if (credentialChanged)
        {
            await service.UpdateAsync(metricSource);
        }
        else
        {
            // a concurrent update may have replaced the credential read above since, and the new one may belong to
            // another provider or endpoint than the settings saved here
            var saved = await service.UpdateKeepingCredentialAsync(metricSource);
            if (!saved)
            {
                throw new ConflictException(nameof(MetricSource), metricSource.Id);
            }
        }

        return new MetricSourceVm(metricSource);
    }
}
