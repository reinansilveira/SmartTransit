using System.ComponentModel.DataAnnotations;
using SmartTransit.Domain.Users;

namespace SmartTransit.Application.Auth;

public sealed record RegisterRequest(
    [property: Required, StringLength(120)] string Name,
    [property: Required, EmailAddress, StringLength(254)] string Email,
    [property: Required, StringLength(128, MinimumLength = 8)] string Password);

public sealed record CreateUserRequest(
    [property: Required, StringLength(120)] string Name,
    [property: Required, EmailAddress, StringLength(254)] string Email,
    [property: Required, StringLength(128, MinimumLength = 8)] string Password,
    UserRole Role);

public sealed record LoginRequest([property: Required] string Email, [property: Required] string Password);

public sealed record RefreshRequest([property: Required] string RefreshToken);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    string TokenType = "Bearer");

public sealed record UserResponse(Guid Id, string Name, string Email, UserRole Role)
{
    public static UserResponse From(User user) => new(user.Id, user.Name, user.Email, user.Role);
}
