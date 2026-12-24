using Application.Bases;
using Application.Bases.Exceptions;
using Application.Users;
using Domain.AccessTokens;
using Domain.Policies;

namespace Application.AccessTokens;

public class CreateAccessTokenPayload
{
    public string Name { get; set; }

    public string Type { get; set; }

    public PolicyStatement[] Permissions { get; set; } = [];
}

public class CreateAccessToken : CreateAccessTokenPayload, IRequest<AccessToken>
{
    public Guid OrganizationId { get; set; }

    public PolicyStatement[] CurrentUserPermissions { get; set; } = [];
}

public class CreateAccessTokenValidator : AbstractValidator<CreateAccessToken>
{
    public CreateAccessTokenValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"));

        RuleFor(x => x.Type)
            .Must(AccessTokenTypes.IsDefined).WithErrorCode(ErrorCodes.Invalid("type"));
    }
}

public class CreateAccessTokenHandler(IAccessTokenService service, ICurrentUser currentUser)
    : IRequestHandler<CreateAccessToken, AccessToken>
{
    public async ValueTask<AccessToken> Handle(CreateAccessToken request, CancellationToken cancellationToken)
    {
        AccessTokenAuthorization.EnsureCanAssign(request.CurrentUserPermissions, request.Type, request.Permissions);

        var isNameUsed = await service.IsNameUsedAsync(request.OrganizationId, request.Name);
        if (isNameUsed)
        {
            throw new BusinessException(ErrorCodes.NameHasBeenUsed);
        }

        var accessToken =
            new AccessToken(request.OrganizationId, currentUser.Id, request.Name, request.Type, request.Permissions);

        await service.AddOneAsync(accessToken);

        return accessToken;
    }
}
