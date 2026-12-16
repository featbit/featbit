using System.Text.RegularExpressions;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class CreateMetricPayload : MetricPayload
{
    /// <summary>
    /// Unique in the project and fixed after creation. Starts with a lowercase letter, followed by lowercase letters,
    /// digits or underscores, e.g. "checkout_error_rate".
    /// </summary>
    public string Key { get; set; }
}

public class CreateMetric : CreateMetricPayload, IRequest<MetricVm>
{
    public Guid ProjectId { get; set; }

    public CreateMetric(Guid projectId, CreateMetricPayload payload)
    {
        ProjectId = projectId;

        Key = payload.Key;
        Name = payload.Name;
        Description = payload.Description;
        Category = payload.Category;
        FractionDigits = payload.FractionDigits;
        ResultSemantics = payload.ResultSemantics;
        ResultContract = payload.ResultContract;
    }

    public Metric AsMetric()
    {
        return new Metric(ProjectId, Key, Name, Description, Category, FractionDigits);
    }
}

public partial class CreateMetricValidator : AbstractValidator<CreateMetric>
{
    public CreateMetricValidator()
    {
        RuleFor(x => x.Key)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("key"))
            .MaximumLength(128).WithErrorCode(ErrorCodes.Invalid("key"))
            .Matches(KeyRegex()).WithErrorCode(ErrorCodes.Invalid("key"));

        Include(new MetricPayloadValidator());
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex KeyRegex();
}

public class CreateMetricHandler(IMetricService service, ICurrentUser currentUser)
    : IRequestHandler<CreateMetric, MetricVm>
{
    public async ValueTask<MetricVm> Handle(CreateMetric request, CancellationToken cancellationToken)
    {
        var keyUsed = await service.AnyAsync(x => x.ProjectId == request.ProjectId && x.Key == request.Key);
        if (keyUsed)
        {
            throw new BusinessException(ErrorCodes.KeyHasBeenUsed);
        }

        var metric = request.AsMetric();
        var version = new MetricVersion(
            Guid.Empty,
            1,
            request.ResultSemantics,
            request.ResultContract,
            currentUser.Id
        );

        // the unique index catches a create with the same key that ran in between
        var added = await service.TryAddAsync(metric, version);
        if (!added)
        {
            throw new BusinessException(ErrorCodes.KeyHasBeenUsed);
        }

        return new MetricVm(metric, [version]);
    }
}
