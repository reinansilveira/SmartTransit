using Microsoft.Extensions.Logging;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Users;

namespace SmartTransit.Application.Auth;

public sealed class AuthService(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<AuthService> logger)
{
    private const string InvalidCredentials = "E-mail ou senha inválidos.";

    // Hash gerado uma vez para gastar o mesmo tempo quando o e-mail não existe (evita enumeração por tempo de resposta).
    private readonly Lazy<string> _dummyHash = new(() => passwordHasher.Hash(Guid.NewGuid().ToString()));

    public Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default) =>
        CreateUserAsync(new CreateUserRequest(request.Name, request.Email, request.Password, UserRole.Passenger), ct);

    public async Task<UserResponse> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var email = User.NormalizeEmail(request.Email);
        if (await users.EmailExistsAsync(email, ct))
            throw new ConflictException("E-mail já cadastrado.");

        var user = new User(request.Name, email, passwordHasher.Hash(request.Password), request.Role, clock.GetUtcNow());
        users.Add(user);
        await unitOfWork.SaveChangesAsync(ct);
        return UserResponse.From(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByEmailAsync(request.Email.Trim().ToLowerInvariant(), ct);
        var valid = passwordHasher.Verify(request.Password, user?.PasswordHash ?? _dummyHash.Value);
        if (user is null || !valid)
            throw new AuthenticationFailedException(InvalidCredentials);

        var response = IssueTokens(user, out _);
        await unitOfWork.SaveChangesAsync(ct);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var stored = await refreshTokens.GetByHashAsync(tokenService.HashRefreshToken(request.RefreshToken), ct)
                     ?? throw new AuthenticationFailedException("Refresh token inválido.");

        if (stored.WasRotated)
        {
            // Token já trocado sendo reutilizado: alguém copiou. Derruba todas as sessões do usuário.
            logger.LogWarning("Reuso de refresh token detectado para o usuário {UserId}", stored.UserId);
            await refreshTokens.RevokeAllForUserAsync(stored.UserId, now, ct);
            await unitOfWork.SaveChangesAsync(ct);
            throw new AuthenticationFailedException("Refresh token inválido.");
        }

        if (!stored.IsActive(now))
            throw new AuthenticationFailedException("Refresh token expirado ou revogado.");

        var user = await users.GetByIdAsync(stored.UserId, ct)
                   ?? throw new AuthenticationFailedException("Refresh token inválido.");

        var response = IssueTokens(user, out var replacement);
        stored.Revoke(now, replacement.Id);
        await unitOfWork.SaveChangesAsync(ct);
        return response;
    }

    public async Task LogoutAsync(RefreshRequest request, CancellationToken ct = default)
    {
        var stored = await refreshTokens.GetByHashAsync(tokenService.HashRefreshToken(request.RefreshToken), ct);
        if (stored is null)
            return;

        stored.Revoke(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<UserResponse> GetUserAsync(Guid id, CancellationToken ct = default) =>
        UserResponse.From(await users.GetByIdAsync(id, ct) ?? throw new NotFoundException("Usuário", id));

    private AuthResponse IssueTokens(User user, out RefreshToken refreshToken)
    {
        var access = tokenService.CreateAccessToken(user);
        var rawRefresh = tokenService.GenerateRefreshToken();
        refreshToken = new RefreshToken(user.Id, tokenService.HashRefreshToken(rawRefresh), clock.GetUtcNow(),
            tokenService.RefreshTokenLifetime);
        refreshTokens.Add(refreshToken);
        return new AuthResponse(access.Token, access.ExpiresAt, rawRefresh, refreshToken.ExpiresAt);
    }
}
