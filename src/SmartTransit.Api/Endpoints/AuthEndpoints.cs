using System.Security.Claims;
using SmartTransit.Api.Infrastructure;
using SmartTransit.Application.Auth;

namespace SmartTransit.Api.Endpoints;

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Autenticação").RequireRateLimiting("public");

        auth.MapPost("/register", async (RegisterRequest request, AuthService service, CancellationToken ct) =>
            {
                var user = await service.RegisterAsync(request, ct);
                return TypedResults.Created("/api/auth/me", user);
            })
            .WithSummary("Cadastra um passageiro")
            .ProducesProblem(StatusCodes.Status409Conflict);

        auth.MapPost("/login", (LoginRequest request, AuthService service, CancellationToken ct) =>
                service.LoginAsync(request, ct))
            .WithSummary("Troca e-mail e senha por access token e refresh token")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/refresh", (RefreshRequest request, AuthService service, CancellationToken ct) =>
                service.RefreshAsync(request, ct))
            .WithSummary("Renova os tokens. O refresh token usado é invalidado (rotação)")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", async (RefreshRequest request, AuthService service, CancellationToken ct) =>
            {
                await service.LogoutAsync(request, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Revoga um refresh token");

        auth.MapGet("/me", (ClaimsPrincipal user, AuthService service, CancellationToken ct) =>
                service.GetUserAsync(user.GetUserId(), ct))
            .RequireAuthorization()
            .WithSummary("Dados do usuário autenticado");

        app.MapPost("/api/users", async (CreateUserRequest request, AuthService service, CancellationToken ct) =>
            {
                var user = await service.CreateUserAsync(request, ct);
                return TypedResults.Created($"/api/users/{user.Id}", user);
            })
            .RequireAuthorization(Policies.Admin)
            .WithTags("Autenticação")
            .WithSummary("Cria usuário com papel definido (ex.: Tracker para um equipamento embarcado)");
    }
}
