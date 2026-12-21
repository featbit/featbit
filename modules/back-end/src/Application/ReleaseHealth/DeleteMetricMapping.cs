using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetricMapping : IRequest<bool>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public Guid Id { get; set; }
}

public class DeleteMetricMappingHandler(IFeatureFlagService flags, IFlagMetricMappingService mappings)
    : IRequestHandler<DeleteMetricMapping, bool>
{
    public async ValueTask<bool> Handle(DeleteMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var mapping = await mappings.GetAsync(request.Id);
        if (mapping.FlagId != flag.Id)
        {
            throw new EntityNotFoundException(nameof(FlagMetricMapping), request.Id.ToString());
        }

        await mappings.DeleteOneAsync(mapping.Id);

        return true;
    }
}
