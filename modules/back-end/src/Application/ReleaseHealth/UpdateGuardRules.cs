using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateGuardRulesPayload
{
    /// <summary>
    /// Every alert rule of the mapping. It replaces the saved rules: a rule that is left out is removed, and an empty
    /// list makes the mapping a Trend mapping.
    /// </summary>
    public List<GuardRule> Rules { get; set; }
}

public class UpdateGuardRules : UpdateGuardRulesPayload, IRequest<MetricMappingVm>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public Guid Id { get; set; }

    public UpdateGuardRules(Guid envId, string key, Guid id, UpdateGuardRulesPayload payload)
    {
        EnvId = envId;
        Key = key;
        Id = id;
        Rules = payload.Rules;
    }
}

public class UpdateGuardRulesValidator : AbstractValidator<UpdateGuardRules>
{
    public UpdateGuardRulesValidator()
    {
        RuleFor(x => x.Rules)
            .NotNull().WithErrorCode(ErrorCodes.Required("rules"));

        RuleFor(x => x.Rules)
            .Must(rules => rules.All(rule => rule?.IsValid() == true))
            .When(x => x.Rules != null)
            .WithErrorCode(ErrorCodes.Invalid("rules"));
    }
}

public class UpdateGuardRulesHandler(
    IFeatureFlagService flags,
    IEnvironmentService environments,
    IWebhookService webhooks,
    IFlagMetricMappingService mappings) : IRequestHandler<UpdateGuardRules, MetricMappingVm>
{
    public async ValueTask<MetricMappingVm> Handle(UpdateGuardRules request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var mapping = await mappings.GetAsync(request.Id);
        if (mapping.FlagId != flag.Id)
        {
            throw new EntityNotFoundException(nameof(FlagMetricMapping), request.Id.ToString());
        }

        var env = await environments.GetResourceDescriptorAsync(flag.EnvId);
        await webhooks.EnsureExistAsync(env.Organization.Id, request.Rules.Select(x => x.WebhookId).ToArray());

        mapping.UpdateRules(request.Rules);
        await mappings.UpdateAsync(mapping);

        return new MetricMappingVm(mapping);
    }
}
