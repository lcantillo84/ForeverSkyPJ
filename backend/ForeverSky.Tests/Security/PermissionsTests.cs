using ForeverSky.Api.Security;
using ForeverSky.Domain.Users;

namespace ForeverSky.Tests.Security;

public class PermissionsTests
{
    [Fact]
    public void Owner_has_every_permission()
    {
        Assert.Equal(Permissions.All.Order(), Permissions.ForRoles([Roles.Owner]));
    }

    [Fact]
    public void Viewer_can_only_view_pilots()
    {
        Assert.Equal([Permissions.PilotsView], Permissions.ForRoles([Roles.Viewer]));
    }

    [Theory]
    [InlineData(Permissions.UsersManage)]
    [InlineData(Permissions.AiUse)]
    public void Admin_cannot_use_owner_only_permissions(string permission)
    {
        Assert.DoesNotContain(permission, Permissions.ForRoles([Roles.Admin]));
    }

    [Fact]
    public void Every_permission_has_at_least_one_known_role()
    {
        Assert.All(Permissions.RolesByPermission, p =>
        {
            Assert.NotEmpty(p.Value);
            Assert.All(p.Value, role => Assert.Contains(role, Roles.All));
        });
    }

    [Fact]
    public void Unknown_role_gets_nothing()
    {
        Assert.Empty(Permissions.ForRoles(["Stranger"]));
    }
}
