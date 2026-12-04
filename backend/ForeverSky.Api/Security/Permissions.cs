using ForeverSky.Domain.Users;

namespace ForeverSky.Api.Security;

public static class Permissions
{
    public const string SignedIn = "SignedIn";

    public const string PilotsView = "Pilots.View";
    public const string PilotsEdit = "Pilots.Edit";
    public const string FinanceView = "Finance.View";
    public const string FinanceEdit = "Finance.Edit";
    public const string OrdersView = "Orders.View";
    public const string OrdersManage = "Orders.Manage";
    public const string UsersManage = "Users.Manage";
    public const string AiUse = "AI.Use";
    public const string StudioEdit = "Studio.Edit";

    public static readonly IReadOnlyDictionary<string, string[]> RolesByPermission = new Dictionary<string, string[]>
    {
        [PilotsView] = [Roles.Owner, Roles.Admin, Roles.Viewer],
        [PilotsEdit] = [Roles.Owner, Roles.Admin],
        [FinanceView] = [Roles.Owner, Roles.Admin],
        [FinanceEdit] = [Roles.Owner, Roles.Admin],
        [OrdersView] = [Roles.Owner, Roles.Admin],
        [OrdersManage] = [Roles.Owner, Roles.Admin],
        [UsersManage] = [Roles.Owner],
        [AiUse] = [Roles.Owner],
        [StudioEdit] = [Roles.Owner, Roles.Admin],
    };

    public static IReadOnlyList<string> All => [.. RolesByPermission.Keys];

    public static IReadOnlyList<string> ForRoles(IEnumerable<string> roles)
    {
        var set = roles.ToHashSet(StringComparer.Ordinal);
        return [.. RolesByPermission.Where(p => p.Value.Any(set.Contains)).Select(p => p.Key).Order()];
    }
}
