using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateMetricSource : MetricSourcePayload, IRequest<MetricSourceVm>
{
    public Guid Id { get; set; }

    public UpdateMetricSource(Guid id, MetricSourcePayload payload)
    {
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
        var metricSource = await service.GetAsync(request.Id);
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
            // don't write back the credential read above: a concurrent update may have replaced it since,
            // and if that update also changed the provider, the stored credential belongs to another provider
            var saved = await service.UpdateKeepingCredentialAsync(metricSource);
            if (!saved)
            {
                throw new ConflictException(nameof(MetricSource), metricSource.Id);
            }
        }

        return new MetricSourceVm(metricSource);
    }
}
