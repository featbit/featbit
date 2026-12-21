using Application.Insights;
using Application.Usages;
using Application.Services;
using Domain.Messages;
using Infrastructure.MQ;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;

namespace Infrastructure.UnitTests.MQ;

public class MqServiceCollectionExtensionsTests
{
    private static ServiceProvider CreateSut()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<IEndUserService>());
        services.AddSingleton(new UsageTracker(Options.Create(new UsageTrackingOptions())));
        services.AddSingleton(new InsightsTracker(Options.Create(new InsightsTrackingOptions())));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [MqProvider.SectionName] = MqProvider.Kafka })
            .Build();
        services.AddMq(configuration);

        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(Topics.EndUser, typeof(EndUserMessageHandler))]
    [InlineData(Topics.Usage, typeof(UsageMessageHandler))]
    [InlineData(Topics.Insights, typeof(InsightMessageHandler))]
    public void AddMq_DatabaseWritingTopic_RegistersAReadOnlyGuardedHandler(string topic, Type innerType)
    {
        using var provider = CreateSut();

        var handler = provider.GetRequiredKeyedService<IMessageHandler>(topic);

        var guarded = Assert.IsType<ReadOnlyGuardedMessageHandler>(handler);
        Assert.IsType(innerType, guarded.Inner);
    }

    [Fact]
    public void AddMq_ControlPlaneWebHooks_RegistersTheHandlerUnguarded()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [MqProvider.SectionName] = MqProvider.Kafka })
            .Build();

        services.AddMq(configuration);

        var descriptor = Assert.Single(services, d => d.IsKeyedService && Equals(d.ServiceKey, ControlPlaneTopics.ControlPlaneWebHooks));
        Assert.NotNull(descriptor.KeyedImplementationType);
    }
}
