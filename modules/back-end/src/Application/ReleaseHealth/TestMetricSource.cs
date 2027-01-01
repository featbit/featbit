using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class TestMetricSource : IRequest<ConnectionTestResult>
{
    public Guid EnvId { get; set; }
    public Guid Id { get; set; }
}

public class TestMetricSourceHandler(
    IMetricSourceService service,
    ICredentialProtector protector,
    IEnumerable<IConnectionTester> testers) : IRequestHandler<TestMetricSource, ConnectionTestResult>
{
    public async ValueTask<ConnectionTestResult> Handle(
        TestMetricSource request,
        CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.EnvId, request.Id);
        var credential = metricSource.Credential == null
            ? null
            : protector.Unprotect(metricSource.EnvId, metricSource.Credential);

        var tester = testers.Single(x => x.ProviderType == metricSource.ProviderType);

        return await tester.TestAsync(metricSource.Settings, credential, cancellationToken);
    }
}
