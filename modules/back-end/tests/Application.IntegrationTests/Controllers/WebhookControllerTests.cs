using System.Net;
using System.Net.Http.Json;
using Application.Bases.Exceptions;
using Application.Services;
using Application.Webhooks;
using Domain.Webhooks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Application.IntegrationTests.Controllers;

[Trait("Category", "Host")]
[Collection(nameof(TestApp))]
public class WebhookControllerTests(TestApp app)
{
    [Fact]
    public async Task ByIdOperations_UseCurrentOrganizationAndRouteId()
    {
        var orgId = TestWorkspace.OrganizationId;
        var id = Guid.NewGuid();
        var path = $"/api/v1/webhooks/{id}";
        var service = new Mock<IWebhookService>(MockBehavior.Strict);
        service.Setup(x => x.GetAsync(orgId, id))
            .ThrowsAsync(new EntityNotFoundException(nameof(Webhook), id.ToString()));
        service.Setup(x => x.DeleteAsync(orgId, id))
            .ThrowsAsync(new EntityNotFoundException(nameof(Webhook), id.ToString()));
        service.Setup(x => x.GetDeliveriesAsync(orgId, id, It.IsAny<WebhookDeliveryFilter>()))
            .ThrowsAsync(new EntityNotFoundException(nameof(Webhook), id.ToString()));
        using var factory = app.WithServices(services => services.Replace(ServiceDescriptor.Singleton(service.Object)));
        using var client = await app.CreateAuthenticatedClientAsync(factory, includeTenantContext: true);
        var cancellationToken = TestContext.Current.CancellationToken;

        using var update = await client.PutAsJsonAsync(path, new
        {
            orgId = Guid.NewGuid(),
            id = Guid.NewGuid(),
            name = "Webhook",
            url = "https://example.com",
            scopes = new[] { "*" },
            events = new[] { WebhookEvents.FlagEvents.Created },
            payloadTemplateType = PayloadTemplateType.Default,
            payloadTemplate = "{}"
        }, cancellationToken);
        using var delete = await client.DeleteAsync(path, cancellationToken);
        using var deliveries = await client.GetAsync($"{path}/deliveries", cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deliveries.StatusCode);
        service.VerifyAll();
    }
}
