namespace ForeverSky.Api.Auth;

public record MeResponse(string Email, string DisplayName, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions, bool TwoFactorEnabled);

public record LoginResult(MeResponse? Me, bool RequiresTwoFactor);

public record TwoFactorLoginRequest(string Code, bool IsRecoveryCode);
