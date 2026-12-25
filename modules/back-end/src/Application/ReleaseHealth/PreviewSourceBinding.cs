using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class PreviewSourceBinding : SourceBindingPayload, IRequest<PreviewResult>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }

    public PreviewSourceBinding(Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        EnvId = envId;
        MetricId = metricId;
        MetricSourceId = payload.MetricSourceId;
        QueryConfiguration = payload.QueryConfiguration;
    }
}

public class PreviewSourceBindingValidator : AbstractValidator<PreviewSourceBinding>
{
    public PreviewSourceBindingValidator()
    {
        Include(new SourceBindingPayloadValidator());
    }
}

public class PreviewSourceBindingHandler(
    IMetricService metrics,
    IMetricSourceService sources,
    ICredentialProtector protector,
    IEnumerable<IConnectionTester> testers) : IRequestHandler<PreviewSourceBinding, PreviewResult>
{
    public async ValueTask<PreviewResult> Handle(PreviewSourceBinding request, CancellationToken cancellationToken)
    {
        var metric = await metrics.GetAsync(request.MetricId);
        var source = await sources.GetAsync(request.MetricSourceId);
        if (source.EnvId != request.EnvId)
        {
            throw new EntityNotFoundException(nameof(MetricSource), request.MetricSourceId.ToString());
        }

        var config = request.QueryConfiguration;
        if (!config.MatchesProvider(source.ProviderType))
        {
            throw new BusinessException(ErrorCodes.QueryProviderMismatch);
        }

        var credential = source.Credential == null
            ? null
            : protector.Unprotect(source.EnvId, source.Credential);

        var tester = testers.Single(x => x.ProviderType == source.ProviderType);
        var now = DateTime.UtcNow;
        var result = await tester.PreviewAsync(
            source.Settings, credential, config, now - PreviewResult.Range, now, cancellationToken
        );

        return result.Success ? result.CheckAgainst(metric.GetCurrentVersion().ResultContract) : result;
    }
}
