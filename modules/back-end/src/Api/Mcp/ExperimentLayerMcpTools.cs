using System.ComponentModel;
using Api.Authorization;
using Application.Bases.Models;
using Application.Experiments.ExperimentLayers;
using Application.Services;
using Domain.Policies;
using ModelContextProtocol.Server;

namespace Api.Mcp;

[McpServerToolType]
public class ExperimentLayerMcpTools(
    ISender mediator,
    IExperimentService experimentService,
    IHttpContextAccessor httpContextAccessor,
    IPermissionChecker permissionChecker)
{
    [McpServerTool(Name = "featbit_experiment_list_layers")]
    [Description("List registered experiment layers in the environment attached to a experiment experiment.")]
    public async Task<PagedResult<ExperimentLayerVm>> ListLayers(
        [Description("Experiment experiment id used to resolve the FeatBit environment.")]
        Guid experimentId,
        [Description("Optional layer status filter: active or archived.")]
        string status = "active",
        [Description("Optional layer key filter.")]
        string key = "",
        [Description("Page index, 1-based.")]
        int pageIndex = 1,
        [Description("Page size.")]
        int pageSize = 50)
    {
        var envId = await ResolveAuthorizedEnvIdAsync(experimentId);

        return await mediator.Send(new GetExperimentLayerList
        {
            EnvId = envId,
            Filter = new ExperimentLayerFilter
            {
                Status = status,
                Key = key,
                PageIndex = Math.Max(pageIndex - 1, 0),
                PageSize = pageSize
            }
        });
    }

    [McpServerTool(Name = "featbit_experiment_create_layer")]
    [Description("Create a registered experiment layer in the environment attached to a experiment experiment. Requires confirmedByUser=true after explicit user approval.")]
    public async Task<ExperimentLayerVm> CreateLayer(
        [Description("Experiment experiment id used to resolve the FeatBit environment.")]
        Guid experimentId,
        [Description("Layer creation payload.")]
        ExperimentMcpLayerCreateRequest request)
    {
        if (request is null)
        {
            throw new ArgumentException("Layer request is required.");
        }

        EnsureConfirmed(request.ConfirmedByUser);
        var envId = await ResolveAuthorizedEnvIdAsync(experimentId);

        return await mediator.Send(new CreateExperimentLayer
        {
            EnvId = envId,
            Request = request.ToCreateRequest()
        });
    }

    [McpServerTool(Name = "featbit_experiment_update_layer")]
    [Description("Update a registered experiment layer. Requires confirmedByUser=true after explicit user approval because active runs may depend on this layer.")]
    public async Task<ExperimentLayerVm> UpdateLayer(
        [Description("Experiment experiment id used to resolve the FeatBit environment.")]
        Guid experimentId,
        [Description("Experiment layer id.")]
        Guid layerId,
        [Description("Layer update payload.")]
        ExperimentMcpLayerUpdateRequest request)
    {
        if (request is null)
        {
            throw new ArgumentException("Layer request is required.");
        }

        EnsureConfirmed(request.ConfirmedByUser);
        var envId = await ResolveAuthorizedEnvIdAsync(experimentId);

        return await mediator.Send(new UpdateExperimentLayer
        {
            EnvId = envId,
            Id = layerId,
            Request = request.ToUpdateRequest()
        });
    }

    [McpServerTool(Name = "featbit_experiment_archive_layer")]
    [Description("Archive a registered experiment layer. Requires confirmedByUser=true after explicit user approval.")]
    public async Task<bool> ArchiveLayer(
        [Description("Experiment experiment id used to resolve the FeatBit environment.")]
        Guid experimentId,
        [Description("Experiment layer id.")]
        Guid layerId,
        [Description("Must be true only after the user explicitly approves archiving this layer.")]
        bool confirmedByUser)
    {
        if (!confirmedByUser)
        {
            throw new ArgumentException("confirmedByUser is required.");
        }

        var envId = await ResolveAuthorizedEnvIdAsync(experimentId);

        return await mediator.Send(new ArchiveExperimentLayer
        {
            EnvId = envId,
            Id = layerId
        });
    }

    private static void EnsureConfirmed(bool confirmedByUser)
    {
        if (!confirmedByUser)
        {
            throw new ArgumentException("confirmedByUser is required.");
        }
    }

    private async Task<Guid> ResolveAuthorizedEnvIdAsync(Guid experimentId)
    {
        var envId = await experimentService.GetEnvIdAsync(experimentId);
        await EnsureCanAccessEnvPermissionAsync(envId);
        return envId;
    }

    private async Task EnsureCanAccessEnvPermissionAsync(Guid envId)
    {
        var httpContext = httpContextAccessor.HttpContext
                          ?? throw new InvalidOperationException("MCP request context is unavailable.");

        httpContext.Request.RouteValues["envId"] = envId.ToString();
        var requirement = new PermissionRequirement(Permissions.CanAccessEnv);

        if (!await permissionChecker.IsGrantedAsync(httpContext, requirement))
        {
            throw new UnauthorizedAccessException($"Current principal cannot access environment {envId}.");
        }
    }
}

public class ExperimentMcpLayerCreateRequest
{
    [Description("Must be true only after the user explicitly approves creating this layer.")]
    public bool ConfirmedByUser { get; set; }

    [Description("Layer display name.")]
    public string Name { get; set; } = string.Empty;

    [Description("Stable layer key used for bucket hashing and mutual-exclusion grouping.")]
    public string Key { get; set; } = string.Empty;

    [Description("Layer description.")]
    public string Description { get; set; } = string.Empty;

    [Description("Assignment unit selector shared by runs in this layer. Defaults to user.keyId.")]
    public string AssignmentUnitSelector { get; set; } = "user.keyId";

    public CreateExperimentLayerRequest ToCreateRequest() => new()
    {
        Name = Name,
        Key = Key,
        Description = Description,
        AssignmentUnitSelector = AssignmentUnitSelector
    };
}

public class ExperimentMcpLayerUpdateRequest
{
    [Description("Must be true only after the user explicitly approves updating this layer.")]
    public bool ConfirmedByUser { get; set; }

    [Description("Layer display name.")]
    public string Name { get; set; } = string.Empty;

    [Description("Layer description.")]
    public string Description { get; set; } = string.Empty;

    [Description("Assignment unit selector shared by runs in this layer. Defaults to user.keyId.")]
    public string AssignmentUnitSelector { get; set; } = "user.keyId";

    public UpdateExperimentLayerRequest ToUpdateRequest() => new()
    {
        Name = Name,
        Description = Description,
        AssignmentUnitSelector = AssignmentUnitSelector
    };
}
