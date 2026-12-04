using ForeverSky.Api.Auth;

namespace ForeverSky.Tests.Auth;

public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    [Fact]
    public void Valid_request_passes() =>
        Assert.True(_validator.Validate(new LoginRequest("owner@foreversky.com", "a-long-password")).IsValid);

    [Theory]
    [InlineData("", "password")]
    [InlineData("not-an-email", "password")]
    [InlineData("owner@foreversky.com", "")]
    public void Invalid_request_fails(string email, string password) =>
        Assert.False(_validator.Validate(new LoginRequest(email, password)).IsValid);
}
