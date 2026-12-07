using Domain.ReleaseMetricSourceConnections;

namespace Application.ReleaseMetricSourceConnections;

public class CreateMetricSourceConnection : MetricSourceConnectionPayload, IRequest<MetricSourceConnectionVm>
{
    public Guid EnvId { get; set; }

    public CreateMetricSourceConnection(Guid envId, MetricSourceConnectionPayload payload)
    {
        EnvId = envId;

        Name = payload.Name;
        ProviderType = payload.ProviderType;
        ProviderConfig = payload.ProviderConfig;
        Authentication = payload.Authentication;
    }

    public ReleaseMetricSourceConnection AsReleaseMetricSourceConnection()
    {
        return new ReleaseMetricSourceConnection(EnvId, Name.Trim(), ProviderType, AsSettings());
    }
}

public class CreateMetricSourceConnectionValidator : AbstractValidator<CreateMetricSourceConnection>
{
    public CreateMetricSourceConnectionValidator()
    {
        Include(new MetricSourceConnectionPayloadValidator());
    }
}

public class CreateMetricSourceConnectionHandler(IReleaseMetricSourceConnectionService service)
    : IRequestHandler<CreateMetricSourceConnection, MetricSourceConnectionVm>
{
    public async ValueTask<MetricSourceConnectionVm> Handle(
        CreateMetricSourceConnection request,
        CancellationToken cancellationToken)
    {
        var connection = request.AsReleaseMetricSourceConnection();
        await service.AddOneAsync(connection);

        return new MetricSourceConnectionVm(connection);
    }
}
