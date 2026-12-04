using Domain.Evaluation;
using Domain.EndUsers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Domain;

public static class ConfigureServices
{
    public static IServiceCollection AddDomainServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IEvaluator, Evaluator>();
        services.TryAddSingleton<IRuleMatcher, RuleMatcher>();

        services.TryAddSingleton<EndUserDeduplicator>();
        services.TryAddTransient<EndUserReporter>();

        return services;
    }
}
