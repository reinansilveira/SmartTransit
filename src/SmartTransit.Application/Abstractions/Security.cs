using SmartTransit.Domain.Users;

namespace SmartTransit.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
    TimeSpan RefreshTokenLifetime { get; }
    string GenerateRefreshToken();
    string HashRefreshToken(string refreshToken);
}
