using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Streaming.Services;

namespace Infrastructure.IntegrationTests.Services;

public abstract class RelayProxyServiceTestBase : IntegrationTestBase, IAsyncLifetime
{
    protected readonly Guid OrganizationId = Guid.NewGuid();
    protected readonly Guid ProjectId = Guid.NewGuid();
    protected readonly Guid EnvId = Guid.NewGuid();
    protected readonly string ProxyKey = $"rp-{Guid.NewGuid():N}";
    protected const string SecretValue = "test";

    private ServiceProvider? _services;
    private IRelayProxyService _sut = null!;

    public async ValueTask InitializeAsync()
    {
        if (DockerAvailability.IsAvailable)
        {
            _sut = await SetupAsync();
        }
    }

    protected abstract Task<IRelayProxyService> SetupAsync();

    protected IRelayProxyService CreateService(string provider, IServiceCollection services)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["DbProvider"] = provider }).Build();
        _services = services.BuildServiceProvider();
        return new RelayProxyService(config, _services);
    }

    public virtual ValueTask DisposeAsync() => _services?.DisposeAsync() ?? ValueTask.CompletedTask;

    [DockerFact]
    public async Task GetSecretsAsync_ReturnsScopedEnvironmentSecret()
    {
        var secrets = await _sut.GetSecretsAsync(ProxyKey);

        var secret = Assert.Single(secrets);
        Assert.Equal(EnvId, secret.EnvId);
        Assert.Equal(SecretValue, secret.Value);
    }
}
