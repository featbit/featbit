namespace Application.ReleaseMetricSourceConnections;

public class GetMetricSourceConnections : IRequest<IEnumerable<MetricSourceConnectionVm>>
{
    public Guid EnvId { get; set; }
}

public class GetMetricSourceConnectionsHandler(IReleaseMetricSourceConnectionService service)
    : IRequestHandler<GetMetricSourceConnections, IEnumerable<MetricSourceConnectionVm>>
{
    public async ValueTask<IEnumerable<MetricSourceConnectionVm>> Handle(
        GetMetricSourceConnections request,
        CancellationToken cancellationToken)
    {
        var connections = await service.GetListAsync(request.EnvId);

        return connections.Select(connection => new MetricSourceConnectionVm(connection));
    }
}
