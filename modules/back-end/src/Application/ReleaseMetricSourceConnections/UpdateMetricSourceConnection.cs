namespace Application.ReleaseMetricSourceConnections;

public class UpdateMetricSourceConnection : MetricSourceConnectionPayload, IRequest<MetricSourceConnectionVm>
{
    public Guid EnvId { get; set; }

    public Guid Id { get; set; }

    public UpdateMetricSourceConnection(Guid envId, Guid id, MetricSourceConnectionPayload payload)
    {
        EnvId = envId;
        Id = id;

        Name = payload.Name;
        ProviderType = payload.ProviderType;
        ProviderConfig = payload.ProviderConfig;
        Authentication = payload.Authentication;
    }
}

public class UpdateMetricSourceConnectionValidator : AbstractValidator<UpdateMetricSourceConnection>
{
    public UpdateMetricSourceConnectionValidator()
    {
        Include(new MetricSourceConnectionPayloadValidator());
    }
}

public class UpdateMetricSourceConnectionHandler(IReleaseMetricSourceConnectionService service)
    : IRequestHandler<UpdateMetricSourceConnection, MetricSourceConnectionVm>
{
    public async ValueTask<MetricSourceConnectionVm> Handle(
        UpdateMetricSourceConnection request,
        CancellationToken cancellationToken)
    {
        var connection = await service.GetAsync(request.EnvId, request.Id);
        connection.Update(request.Name.Trim(), request.ProviderType, request.AsSettings());

        await service.UpdateAsync(connection);

        return new MetricSourceConnectionVm(connection);
    }
}
