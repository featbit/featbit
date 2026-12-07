namespace Application.ReleaseMetricSourceConnections;

public class GetMetricSourceConnection : IRequest<MetricSourceConnectionVm>
{
    public Guid EnvId { get; set; }

    public Guid Id { get; set; }
}

public class GetMetricSourceConnectionHandler(IReleaseMetricSourceConnectionService service)
    : IRequestHandler<GetMetricSourceConnection, MetricSourceConnectionVm>
{
    public async ValueTask<MetricSourceConnectionVm> Handle(
        GetMetricSourceConnection request,
        CancellationToken cancellationToken)
    {
        var connection = await service.GetAsync(request.EnvId, request.Id);

        return new MetricSourceConnectionVm(connection);
    }
}
