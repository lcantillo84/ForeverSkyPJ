using FluentValidation;
using ForeverSky.Domain.Users;

namespace ForeverSky.Api.Users;

public record UserSummaryResponse(string Id, string Email, string DisplayName, IReadOnlyList<string> Roles, bool IsActive, bool HasPassword);

public record CreateUserRequest(string Email, string DisplayName, string Role);

public record UpdateUserRequest(string DisplayName, string Role, bool IsActive);

public record PasswordLinkResponse(UserSummaryResponse User, string Link, DateTimeOffset ExpiresAt);

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(r => r.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Role).Must(r => Roles.All.Contains(r)).WithMessage("Choose Owner, Admin or Viewer.");
    }
}

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(r => r.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Role).Must(r => Roles.All.Contains(r)).WithMessage("Choose Owner, Admin or Viewer.");
    }
}
