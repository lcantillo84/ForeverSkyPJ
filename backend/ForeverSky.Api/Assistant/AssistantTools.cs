using System.Text.Json;
using ForeverSky.Api.Security;
using ForeverSky.Api.Users;

namespace ForeverSky.Api.Assistant;

public record AssistantTool(string Label, string Permission, ChatToolSpec Spec, Func<IServiceProvider, JsonElement, IReadOnlyCollection<string>, CancellationToken, Task<object?>> Run);

public static class AssistantTools
{
    public const string RenderChart = "render_chart";

    public static readonly IReadOnlyList<AssistantTool> Data =
    [
        new("user list", Permissions.UsersManage,
            Spec("list_users", "Lists the people who can sign in to the admin site, with their role and whether they are active or still invited."),
            async (sp, _, _, ct) => (await sp.GetRequiredService<UserAdminService>().ListAsync(ct)).Select(u => new { u.DisplayName, u.Email, Role = string.Join(", ", u.Roles), Status = !u.IsActive ? "Disabled" : u.HasPassword ? "Active" : "Invited" })),
    ];

    public static readonly IReadOnlyList<ChatToolSpec> Local =
    [
        Spec(RenderChart, "Draws a chart from a result table. Give the table name, the column for the x axis, and one or more numeric columns. Never type numbers yourself.",
            ("table", "string", "Result table name, e.g. r2.daily"),
            ("x", "string", "Column for the x axis"),
            ("y", "array", "Numeric columns to plot"),
            ("kind", "string", "line or bar"),
            ("title", "string", "Short chart title")),
    ];

    public static IReadOnlyList<AssistantTool> For(IReadOnlyCollection<string> permissions) =>
        [.. Data.Where(t => permissions.Contains(t.Permission))];

    private static string Text(JsonElement input, string name) =>
        input.ValueKind == JsonValueKind.Object && input.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : string.Empty;

    private static ChatToolSpec Spec(string name, string description, params (string Name, string Type, string Description)[] props) =>
        new(name, description,
            props.ToDictionary(p => p.Name, p => p.Type == "array"
                ? JsonSerializer.SerializeToElement(new { type = "array", items = new { type = "string" }, description = p.Description })
                : JsonSerializer.SerializeToElement(new { type = p.Type, description = p.Description })),
            [.. props.Select(p => p.Name).Where(n => n != "kind" && n != "title")]);
}
