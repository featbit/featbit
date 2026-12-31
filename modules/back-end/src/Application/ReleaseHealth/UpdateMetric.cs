using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateMetric : MetricPayload, IRequest<MetricVm>
{
    public Guid ProjectId { get; set; }
    public Guid Id { get; set; }

    public UpdateMetric(Guid projectId, Guid id, MetricPayload payload)
    {
        ProjectId = projectId;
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
        var metric = await service.GetAsync(request.ProjectId, request.Id);

        metric.Update(
            request.Name,
            request.Description,
            request.Category,
            request.FractionDigits,
            request.ResultSemantics,
            request.ResultContract,
            currentUser.Id
        );
        await service.UpdateAsync(metric);

        return new MetricVm(metric, includeVersions: true);
    }
}
