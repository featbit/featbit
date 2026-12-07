namespace Application.ReleaseMetricSourceConnections;

public class DeleteMetricSourceConnection : IRequest<bool>
{
    public Guid EnvId { get; set; }

    public Guid Id { get; set; }
}

public class DeleteMetricSourceConnectionHandler(IReleaseMetricSourceConnectionService service)
    : IRequestHandler<DeleteMetricSourceConnection, bool>
{
    public async ValueTask<bool> Handle(DeleteMetricSourceConnection request, CancellationToken cancellationToken)
    {
        var connection = await service.GetAsync(request.EnvId, request.Id);
        connection.Delete();

        await service.UpdateAsync(connection);

        return true;
    }
}
