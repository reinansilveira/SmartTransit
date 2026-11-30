using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Users;

namespace SmartTransit.UnitTests.Fakes;

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => "hash:" + password;
    public bool Verify(string password, string hash) => hash == "hash:" + password;
}

internal sealed class FakeTokenService(TimeProvider clock) : ITokenService
{
    private int _counter;

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(7);
    public AccessToken CreateAccessToken(User user) => new("access-" + user.Id, clock.GetUtcNow().AddMinutes(15));
    public string GenerateRefreshToken() => "refresh-" + Interlocked.Increment(ref _counter);
    public string HashRefreshToken(string refreshToken) => "h(" + refreshToken + ")";
}
