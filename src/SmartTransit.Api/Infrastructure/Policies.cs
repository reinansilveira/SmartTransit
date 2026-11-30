using System.Security.Claims;
using SmartTransit.Domain.Users;

namespace SmartTransit.Api.Infrastructure;

internal static class Policies
{
    public const string Admin = "admin";
    public const string Tracker = "tracker";

    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue("sub") ?? throw new InvalidOperationException("Token sem 'sub'."));

    public static IServiceCollection AddSmartTransitPolicies(this IServiceCollection services) =>
        services.AddAuthorizationBuilder()
            .AddPolicy(Admin, p => p.RequireRole(nameof(UserRole.Admin)))
            .AddPolicy(Tracker, p => p.RequireRole(nameof(UserRole.Admin), nameof(UserRole.Tracker)))
            .Services;
}
