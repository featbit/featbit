namespace Application.ReleaseHealth;

public class PreviewSourceBinding : SourceBindingPayload, IRequest<QueryPreview>
{
    public Guid EnvId { get; set; }

    public Guid MetricId { get; set; }

    public PreviewSourceBinding(Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        EnvId = envId;
        MetricId = metricId;

        MetricVersionId = payload.MetricVersionId;
        MetricSourceId = payload.MetricSourceId;
        Query = payload.Query;
    }
}

public class PreviewSourceBindingValidator : AbstractValidator<PreviewSourceBinding>
{
    public PreviewSourceBindingValidator()
    {
        Include(new SourceBindingPayloadValidator());
    }
}

public class PreviewSourceBindingHandler(SourceBindingChecks checks)
    : IRequestHandler<PreviewSourceBinding, QueryPreview>
{
    public async ValueTask<QueryPreview> Handle(PreviewSourceBinding request, CancellationToken cancellationToken)
    {
        var (version, metricSource) = await checks.GetTargetsAsync(request.EnvId, request.MetricId, request);

        return await checks.PreviewAsync(version, metricSource, request.Query, cancellationToken);
    }
}
