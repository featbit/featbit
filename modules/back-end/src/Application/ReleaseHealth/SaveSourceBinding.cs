using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class SaveSourceBinding : SourceBindingPayload, IRequest<SourceBindingVm>
{
    public Guid EnvId { get; set; }

    public Guid MetricId { get; set; }

    public SaveSourceBinding(Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        EnvId = envId;
        MetricId = metricId;

        MetricVersionId = payload.MetricVersionId;
        MetricSourceId = payload.MetricSourceId;
        Query = payload.Query;
    }
}

public class SaveSourceBindingValidator : AbstractValidator<SaveSourceBinding>
{
    public SaveSourceBindingValidator()
    {
        Include(new SourceBindingPayloadValidator());
    }
}

public class SaveSourceBindingHandler(
    SourceBindingChecks checks,
    ISourceBindingService service,
    ICurrentUser currentUser) : IRequestHandler<SaveSourceBinding, SourceBindingVm>
{
    /// <summary>
    /// Adds the first revision, or the next one when the metric source or query changed. Saving the current
    /// metric source and query again returns the current revision.
    /// </summary>
    public async ValueTask<SourceBindingVm> Handle(SaveSourceBinding request, CancellationToken cancellationToken)
    {
        var (version, metricSource) = await checks.GetTargetsAsync(request.EnvId, request.MetricId, request);

        var current = await service.GetCurrentAsync(request.EnvId, version.Id);
        if (current != null && current.HasSameSource(request.MetricSourceId, request.Query))
        {
            return new SourceBindingVm(current);
        }

        // the same check as the preview, since a query that fails it must not be saved
        var preview = await checks.PreviewAsync(version, metricSource, request.Query, cancellationToken);
        if (!preview.Success)
        {
            throw new BusinessException(ErrorCodes.QueryPreviewFailed);
        }

        var binding = new SourceBinding(
            request.EnvId,
            request.MetricId,
            version.Id,
            metricSource.Id,
            (current?.Revision ?? 0) + 1,
            request.Query,
            currentUser.Id
        );

        var added = await service.TryAddAsync(binding);
        if (!added)
        {
            throw new ConflictException(nameof(SourceBinding), version.Id);
        }

        return new SourceBindingVm(binding);
    }
}
