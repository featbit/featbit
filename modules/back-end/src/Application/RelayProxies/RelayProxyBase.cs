using Application.Bases;
using Domain.RelayProxies;

namespace Application.RelayProxies;

public abstract class RelayProxyBase
{
    protected RelayProxyBase()
    {
    }

    protected RelayProxyBase(RelayProxyBase payload)
    {
        Name = payload.Name;
        Description = payload.Description;
        IsAllEnvs = payload.IsAllEnvs;
        Scopes = payload.Scopes;
        Agents = payload.Agents;
    }

    public string Name { get; set; }

    public string Description { get; set; }

    public bool IsAllEnvs { get; set; }

    public string[] Scopes { get; set; }

    public Agent[] Agents { get; set; }
}

public class RelayProxyBaseValidator : AbstractValidator<RelayProxyBase>
{
    public RelayProxyBaseValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"));

        RuleFor(x => x.Scopes)
            .Must((proxy, scopes) =>
            {
                if (proxy.IsAllEnvs)
                {
                    return true;
                }

                return scopes is { Length: > 0 } && scopes.All(scope => Guid.TryParse(scope, out _));
            })
            .WithErrorCode(ErrorCodes.Invalid("scopes"));

        RuleFor(x => x.Agents)
            .Must(agents => agents.All(agent => agent.IsValid()))
            .WithErrorCode(ErrorCodes.Invalid("agents"));
    }
}