using FluentValidation;

namespace ForeverSky.Api.Auth;

public record SetPasswordRequest(string UserId, string Token, string Password);

public class SetPasswordRequestValidator : AbstractValidator<SetPasswordRequest>
{
    public SetPasswordRequestValidator()
    {
        RuleFor(r => r.UserId).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Token).NotEmpty().MaximumLength(2000);
        RuleFor(r => r.Password).NotEmpty().MinimumLength(12).MaximumLength(256);
    }
}
