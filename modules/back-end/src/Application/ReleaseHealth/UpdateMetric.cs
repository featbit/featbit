using Application.Services.ReleaseHealth;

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
    }
}

public class UpdateMetricValidator : AbstractValidator<UpdateMetric>
{
    public UpdateMetricValidator()
    {
        Include(new MetricPayloadValidator());
    }
}

public class UpdateMetricHandler(IMetricService service) : IRequestHandler<UpdateMetric, MetricVm>
{
    public async ValueTask<MetricVm> Handle(UpdateMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.Id);

        metric.Update(request.Name, request.Description, request.Category, request.FractionDigits);
        await service.UpdateAsync(metric);

        return new MetricVm(metric);
    }
}
