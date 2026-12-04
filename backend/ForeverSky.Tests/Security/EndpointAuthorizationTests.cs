using System.Reflection;
using ForeverSky.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace ForeverSky.Tests.Security;

public class EndpointAuthorizationTests
{
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    public static TheoryData<string> Actions()
    {
        var data = new TheoryData<string>();
        foreach (var action in AllActions())
        {
            data.Add($"{action.DeclaringType!.Name}.{action.Name}");
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Every_action_declares_a_permission_or_is_explicitly_public(string actionName)
    {
        var action = AllActions().Single(a => $"{a.DeclaringType!.Name}.{a.Name}" == actionName);
        var isPublic = action.GetCustomAttribute<AllowAnonymousAttribute>() is not null
            || action.DeclaringType!.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
        var policies = action.GetCustomAttributes<AuthorizeAttribute>()
            .Concat(action.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>())
            .Select(a => a.Policy)
            .ToList();

        Assert.True(isPublic || policies.Count > 0,
            $"{actionName} needs [Authorize(Policy = Permissions.X)] or [AllowAnonymous].");
        Assert.All(policies, p => Assert.True(
            p == Permissions.SignedIn || Permissions.All.Contains(p!),
            $"{actionName} uses unknown policy '{p}'. Use a constant from Permissions."));
    }

    [Fact]
    public void Public_actions_are_only_the_known_ones()
    {
        var allowed = new HashSet<string> { "AuthController.Login", "HealthController.Get", "StoreController.CreateCheckout", "StoreController.StripeWebhook", "IngestController.Receive", "AuthController.SetPassword", "AuthController.LoginTwoFactor", "SavingsController.Estimate", "QuoteController.Send", "SocialController.Photo" };
        var publicActions = AllActions()
            .Where(a => a.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                || a.DeclaringType!.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(a => $"{a.DeclaringType!.Name}.{a.Name}");

        Assert.All(publicActions, a => Assert.Contains(a, allowed));
    }

    [Fact]
    public void Controllers_are_discovered()
    {
        Assert.NotEmpty(AllActions());
    }

    private static IEnumerable<MethodInfo> AllActions() =>
        ApiAssembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());
}
