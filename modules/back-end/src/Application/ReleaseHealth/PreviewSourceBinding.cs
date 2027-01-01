using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;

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
    IEnvironmentService environments,
    IMetricService metrics,
    IMetricSourceService sources,
    ICredentialProtector protector,
    IEnumerable<IConnectionTester> testers) : IRequestHandler<PreviewSourceBinding, PreviewResult>
{
    public async ValueTask<PreviewResult> Handle(PreviewSourceBinding request, CancellationToken cancellationToken)
    {
        var env = await environments.GetResourceDescriptorAsync(request.EnvId);
        var metric = await metrics.GetAsync(env.Project.Id, request.MetricId);
        var source = await sources.GetAsync(request.EnvId, request.MetricSourceId);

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
