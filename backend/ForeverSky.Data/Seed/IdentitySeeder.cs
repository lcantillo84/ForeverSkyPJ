using ForeverSky.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ForeverSky.Data.Seed;

public class IdentitySeeder(
    RoleManager<IdentityRole> roleManager,
    UserManager<AppUser> userManager,
    IOptions<SeedOptions> options,
    ILogger<IdentitySeeder> logger)
{
    public static readonly IReadOnlyList<(string Email, string Name, string Role)> TestUsers =
    [
        ("owner@local.test", "Test Owner", Roles.Owner),
        ("admin@local.test", "Test Admin", Roles.Admin),
        ("viewer@local.test", "Test Viewer", Roles.Viewer),
    ];

    public async Task SeedAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var seed = options.Value;

        if (seed.TestUsers)
        {
            foreach (var (email, name, role) in TestUsers)
            {
                await EnsureUserAsync(email, name, role, seed.TestUserPassword);
            }
        }
    }

    private async Task EnsureUserAsync(string email, string name, string role, string password)
    {
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogError("Could not create user {Email}: {Errors}", email,
                string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }

        await userManager.AddToRoleAsync(user, role);
        logger.LogInformation("Created user {Email} with role {Role}", email, role);
    }
}
