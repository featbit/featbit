using Application.Bases;
using Application.Bases.Exceptions;
using Domain.Policies;

namespace Application.AccessTokens;

public class UpdateAccessTokenPayload
{
    public string Name { get; set; }

    public PolicyStatement[] Permissions { get; set; } = [];
}

public class UpdateAccessToken : UpdateAccessTokenPayload, IRequest<AccessTokenVm>
{
    public Guid OrganizationId { get; set; }

    public Guid Id { get; set; }

    public PolicyStatement[] CurrentUserPermissions { get; set; } = [];
}

public class UpdateAccessTokenValidator : AbstractValidator<UpdateAccessToken>
{
    public UpdateAccessTokenValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"));
    }
}

public class UpdateAccessTokenHandler(IAccessTokenService service)
    : IRequestHandler<UpdateAccessToken, AccessTokenVm>
{
    public async ValueTask<AccessTokenVm> Handle(UpdateAccessToken request, CancellationToken cancellationToken)
    {
        var accessToken = await service.GetAsync(request.Id);

        AccessTokenAuthorization.EnsureOrganization(accessToken, request.OrganizationId);
        AccessTokenAuthorization.EnsureCanAssign(request.CurrentUserPermissions, accessToken.Type, request.Permissions);

        var accessTokenWithSameName = await service.FindOneAsync(x =>
            x.OrganizationId == request.OrganizationId &&
            x.Id != request.Id &&
            string.Equals(x.Name.ToLower(), request.Name.ToLower())
        );
        if (accessTokenWithSameName != null)
        {
            throw new BusinessException(ErrorCodes.NameHasBeenUsed);
        }

        accessToken.Update(request.Name, request.Permissions);
        await service.UpdateAsync(accessToken);

        return new AccessTokenVm(accessToken);
    }
}
