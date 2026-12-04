using ForeverSky.Api.Security;
using ForeverSky.Api.Users;
using ForeverSky.Data;
using ForeverSky.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ForeverSky.Tests.Users;

public class UserAdminServiceTests : IAsyncLifetime
{
    private ServiceProvider _sp = null!;
    private UserManager<AppUser> _users = null!;
    private UserAdminService _admin = null!;
    private AppUser _owner = null!;

    public async Task InitializeAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<AppUser>(SecurityExtensions.ConfigureIdentity).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
        _sp = services.BuildServiceProvider();
        _users = _sp.GetRequiredService<UserManager<AppUser>>();
        var roles = _sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All) await roles.CreateAsync(new IdentityRole(role));
        _admin = new UserAdminService(_users, Options.Create(new SecurityOptions { AllowedOrigins = ["https://foreversky.com"] }), TimeProvider.System);
        _owner = new AppUser { UserName = "owner@x.com", Email = "owner@x.com", DisplayName = "Owner" };
        await _users.CreateAsync(_owner, "OwnerPassword123");
        await _users.AddToRoleAsync(_owner, Roles.Owner);
    }

    public async Task DisposeAsync() => await _sp.DisposeAsync();

    private static (string Id, string Token) Parse(string link)
    {
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(link).Query);
        return (query["u"]!, query["t"]!);
    }

    [Fact]
    public async Task New_user_gets_no_password_and_a_one_time_link()
    {
        var created = await _admin.CreateAsync(new CreateUserRequest("New@X.com", "New Person", Roles.Admin));

        Assert.False(created.User.HasPassword);
        Assert.Equal("new@x.com", created.User.Email);
        Assert.StartsWith("https://foreversky.com/set-password?u=", created.Link);
        var (id, token) = Parse(created.Link);
        var user = (await _users.FindByIdAsync(id))!;
        Assert.True((await _users.ResetPasswordAsync(user, token, "MyOwnPassword123")).Succeeded);
        Assert.False((await _users.ResetPasswordAsync(user, token, "AnotherPassword123")).Succeeded);
    }

    [Fact]
    public async Task Reset_removes_the_old_password_and_old_links()
    {
        var first = await _admin.CreateAsync(new CreateUserRequest("a@x.com", "A", Roles.Viewer));
        var (id, oldToken) = Parse(first.Link);
        var user = (await _users.FindByIdAsync(id))!;
        await _users.ResetPasswordAsync(user, oldToken, "FirstPassword123");

        var reset = await _admin.ResetPasswordAsync(id);

        user = (await _users.FindByIdAsync(id))!;
        Assert.False(await _users.HasPasswordAsync(user));
        Assert.False((await _users.ResetPasswordAsync(user, oldToken, "Sneaky12345678")).Succeeded);
        Assert.True((await _users.ResetPasswordAsync(user, Parse(reset.Link).Token, "SecondPassword123")).Succeeded);
    }

    [Fact]
    public async Task Duplicate_email_is_rejected()
    {
        await Assert.ThrowsAsync<UserAdminException>(() => _admin.CreateAsync(new CreateUserRequest("OWNER@x.com", "Dup", Roles.Viewer)));
    }

    [Fact]
    public async Task You_cannot_delete_or_disable_yourself()
    {
        await Assert.ThrowsAsync<UserAdminException>(() => _admin.DeleteAsync(_owner.Id, _owner.Id));
        await Assert.ThrowsAsync<UserAdminException>(() => _admin.UpdateAsync(_owner.Id, new UpdateUserRequest("Owner", Roles.Owner, false), _owner.Id));
    }

    [Fact]
    public async Task The_last_active_owner_cannot_be_removed_demoted_or_disabled()
    {
        var other = (await _admin.CreateAsync(new CreateUserRequest("b@x.com", "B", Roles.Admin))).User;

        await Assert.ThrowsAsync<UserAdminException>(() => _admin.DeleteAsync(_owner.Id, other.Id));
        await Assert.ThrowsAsync<UserAdminException>(() => _admin.UpdateAsync(_owner.Id, new UpdateUserRequest("Owner", Roles.Admin, true), other.Id));
        await Assert.ThrowsAsync<UserAdminException>(() => _admin.UpdateAsync(_owner.Id, new UpdateUserRequest("Owner", Roles.Owner, false), other.Id));
    }

    [Fact]
    public async Task With_two_owners_one_can_be_demoted_and_access_changes_sign_them_out()
    {
        var second = (await _admin.CreateAsync(new CreateUserRequest("c@x.com", "C", Roles.Owner))).User;
        var stampBefore = (await _users.FindByIdAsync(second.Id))!.SecurityStamp;

        var updated = await _admin.UpdateAsync(second.Id, new UpdateUserRequest("C", Roles.Viewer, true), _owner.Id);

        Assert.Equal([Roles.Viewer], updated.Roles);
        Assert.NotEqual(stampBefore, (await _users.FindByIdAsync(second.Id))!.SecurityStamp);
    }

    [Fact]
    public async Task Master_owner_is_created_without_password_and_gets_a_setup_link_until_used()
    {
        var link = await _admin.EnsureOwnerAsync("Master@X.com");

        var master = (await _users.FindByEmailAsync("master@x.com"))!;
        Assert.NotNull(link);
        Assert.True(await _users.IsInRoleAsync(master, Roles.Owner));
        Assert.False(await _users.HasPasswordAsync(master));
        await _users.ResetPasswordAsync(master, Parse(link!).Token, "MasterPassword123");
        Assert.Null(await _admin.EnsureOwnerAsync("master@x.com"));
    }

    [Fact]
    public async Task Deleting_another_user_works()
    {
        var other = (await _admin.CreateAsync(new CreateUserRequest("d@x.com", "D", Roles.Viewer))).User;

        await _admin.DeleteAsync(other.Id, _owner.Id);

        Assert.Null(await _users.FindByIdAsync(other.Id));
    }
}
