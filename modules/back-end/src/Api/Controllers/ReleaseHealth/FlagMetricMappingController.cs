using Api.Authentication;
using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/feature-flags/{key}/metric-mappings")]
public class FlagMetricMappingController : ApiControllerBase
{
    /// <summary>
    /// Get release metric list of a feature flag
    /// </summary>
    /// <remarks>
    /// Get the release metrics of a flag, with their alert rules and the latest result of each rule.
    /// </remarks>
    [OpenApi]
    [HttpGet]
    public async Task<ApiResponse<IEnumerable<MetricMappingVm>>> GetListAsync(Guid envId, string key)
    {
        var request = new GetMetricMappings { EnvId = envId, Key = key };
        var mappings = await Mediator.Send(request);

        return Ok(mappings);
    }

    /// <summary>
    /// Get a release metric of a feature flag
    /// </summary>
    /// <remarks>
    /// Get a single metric mapping by ID. A metric mapping connects a flag to a release metric and holds its alert
    /// rules.
    /// </remarks>
    [OpenApi]
    [HttpGet("{id:guid}")]
    public async Task<ApiResponse<MetricMappingVm>> GetAsync(Guid envId, string key, Guid id)
    {
        var request = new GetMetricMapping { EnvId = envId, Key = key, Id = id };
        var mapping = await Mediator.Send(request);

        return Ok(mapping);
    }

    /// <summary>
    /// Add a release metric to a feature flag
    /// </summary>
    /// <remarks>
    /// Add a release metric of the project to a flag, with optional alert rules. Each rule sends its alerts to a
    /// webhook of the organization.
    /// </remarks>
    [OpenApi]
    [HttpPost]
    [Authorize(Permissions.UpdateFlagReleaseMetrics)]
    public async Task<ApiResponse<MetricMappingVm>> CreateAsync(
        Guid envId, string key, CreateMetricMappingPayload payload)
    {
        var request = new CreateMetricMapping(WorkspaceId, OrgId, envId, key, payload);
        var mapping = await Mediator.Send(request);

        return Ok(mapping);
    }

    /// <summary>
    /// Update the alert rules of a feature flag's release metric
    /// </summary>
    /// <remarks>
    /// Replace all alert rules of a metric mapping. A rule that is left out is removed.
    /// </remarks>
    [OpenApi]
    [HttpPut("{id:guid}/rules")]
    [Authorize(Permissions.UpdateFlagReleaseMetrics)]
    public async Task<ApiResponse<MetricMappingVm>> UpdateRulesAsync(
        Guid envId, string key, Guid id, UpdateGuardRulesPayload payload)
    {
        var request = new UpdateGuardRules(WorkspaceId, OrgId, envId, key, id, payload);
        var mapping = await Mediator.Send(request);

        return Ok(mapping);
    }

    /// <summary>
    /// Remove a release metric from a feature flag
    /// </summary>
    /// <remarks>
    /// Remove a release metric and its alert rules from a flag. The metric itself and the alerts so far are kept.
    /// </remarks>
    [OpenApi]
    [HttpDelete("{id:guid}")]
    [Authorize(Permissions.UpdateFlagReleaseMetrics)]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid envId, string key, Guid id)
    {
        var request = new DeleteMetricMapping
        {
            WorkspaceId = WorkspaceId, OrgId = OrgId, EnvId = envId, Key = key, Id = id
        };
        var success = await Mediator.Send(request);

        return Ok(success);
    }
}
