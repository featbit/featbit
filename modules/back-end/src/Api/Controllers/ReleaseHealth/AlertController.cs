using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.Policies;
using Domain.ReleaseHealth;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/feature-flags/{key}/alerts")]
public class AlertController : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResponse<PagedResult<Alert>>> GetListAsync(
        Guid envId, string key, [FromQuery] AlertFilter filter)
    {
        var request = new GetAlerts { EnvId = envId, Key = key, Filter = filter };
        var alerts = await Mediator.Send(request);

        return Ok(alerts);
    }
}
