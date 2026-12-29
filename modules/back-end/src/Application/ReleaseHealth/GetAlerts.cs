using Application.Bases;
using Application.Bases.Models;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetAlerts : IRequest<PagedResult<Alert>>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public AlertFilter Filter { get; set; }
}

public class GetAlertsValidator : AbstractValidator<GetAlerts>
{
    private static readonly long MaxTime = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();

    public GetAlertsValidator()
    {
        RuleFor(x => x.Filter).SetValidator(new PagedRequestValidator());

        RuleFor(x => x.Filter.From)
            .InclusiveBetween(0, MaxTime).WithErrorCode(ErrorCodes.Invalid("from"));

        RuleFor(x => x.Filter.To)
            .InclusiveBetween(0, MaxTime).WithErrorCode(ErrorCodes.Invalid("to"));
    }
}

public class GetAlertsHandler(IFeatureFlagService flags, IAlertService alerts)
    : IRequestHandler<GetAlerts, PagedResult<Alert>>
{
    public async ValueTask<PagedResult<Alert>> Handle(GetAlerts request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);

        return await alerts.GetListAsync(flag.EnvId, flag.Id, request.Filter);
    }
}
