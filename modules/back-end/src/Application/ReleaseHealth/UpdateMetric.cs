using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateMetric : MetricPayload, IRequest<MetricVm>
{
    public Guid Id { get; set; }

    public UpdateMetric(Guid id, MetricPayload payload)
    {
        Id = id;

        Name = payload.Name;
        Description = payload.Description;
        Category = payload.Category;
        FractionDigits = payload.FractionDigits;
        ResultSemantics = payload.ResultSemantics;
        ResultContract = payload.ResultContract;
    }
}

public class UpdateMetricValidator : AbstractValidator<UpdateMetric>
{
    public UpdateMetricValidator()
    {
        Include(new MetricPayloadValidator());
    }
}

public class UpdateMetricHandler(IMetricService service, ICurrentUser currentUser)
    : IRequestHandler<UpdateMetric, MetricVm>
{
    public async ValueTask<MetricVm> Handle(UpdateMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.Id);
        var versions = await service.GetVersionsAsync(metric.Id);

        // a new version is added before the metric is saved, so a concurrent update that added the same version
        // number first stops this one before it changes anything
        var next = versions.Last().Next(request.ResultSemantics, request.ResultContract, currentUser.Id);
        if (next != null)
        {
            var added = await service.TryAddVersionAsync(next);
            if (!added)
            {
                throw new ConflictException(nameof(Metric), metric.Id);
            }

            versions.Add(next);
        }

        metric.Update(request.Name, request.Description, request.Category, request.FractionDigits);
        await service.UpdateAsync(metric);

        return new MetricVm(metric, versions);
    }
}
