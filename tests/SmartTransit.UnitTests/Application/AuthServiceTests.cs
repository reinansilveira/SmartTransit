using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SmartTransit.Application.Auth;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Users;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class AuthServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeUserRepository _users = new();
    private readonly FakeRefreshTokenRepository _tokens = new();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _service = new AuthService(_users, _tokens, new FakePasswordHasher(), new FakeTokenService(_clock),
            new FakeUnitOfWork(), _clock, NullLogger<AuthService>.Instance);
    }

    private async Task<AuthResponse> RegisterAndLoginAsync()
    {
        await _service.RegisterAsync(new RegisterRequest("Ana", "ana@exemplo.com", "senha-forte-123"));
        return await _service.LoginAsync(new LoginRequest("ANA@exemplo.com", "senha-forte-123"));
    }

    [Fact]
    public async Task Cadastro_publico_cria_passageiro_com_senha_em_hash()
    {
        var user = await _service.RegisterAsync(new RegisterRequest("Ana", "ana@exemplo.com", "senha-forte-123"));

        Assert.Equal(UserRole.Passenger, user.Role);
        Assert.Equal("hash:senha-forte-123", _users.Items.Single().PasswordHash);
    }

    [Fact]
    public async Task Nao_permite_email_duplicado()
    {
        await _service.RegisterAsync(new RegisterRequest("Ana", "ana@exemplo.com", "senha-forte-123"));

        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.RegisterAsync(new RegisterRequest("Outra", "ANA@exemplo.com", "outra-senha-123")));
    }

    [Theory]
    [InlineData("ana@exemplo.com", "senha-errada")]
    [InlineData("ninguem@exemplo.com", "senha-forte-123")]
    public async Task Login_invalido_retorna_a_mesma_mensagem(string email, string password)
    {
        await _service.RegisterAsync(new RegisterRequest("Ana", "ana@exemplo.com", "senha-forte-123"));

        var ex = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            _service.LoginAsync(new LoginRequest(email, password)));
        Assert.Equal("E-mail ou senha inválidos.", ex.Message);
    }

    [Fact]
    public async Task Refresh_gera_novos_tokens_e_invalida_o_anterior()
    {
        var login = await RegisterAndLoginAsync();

        var refreshed = await _service.RefreshAsync(new RefreshRequest(login.RefreshToken));

        Assert.NotEqual(login.RefreshToken, refreshed.RefreshToken);
        var old = _tokens.Items.Single(t => t.TokenHash == $"h({login.RefreshToken})");
        Assert.False(old.IsActive(_clock.GetUtcNow()));
    }

    [Fact]
    public async Task Reuso_de_refresh_token_revoga_todas_as_sessoes()
    {
        var login = await RegisterAndLoginAsync();
        var refreshed = await _service.RefreshAsync(new RefreshRequest(login.RefreshToken));

        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            _service.RefreshAsync(new RefreshRequest(login.RefreshToken)));

        // O token legítimo mais novo também caiu: o atacante e a vítima precisam logar de novo.
        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            _service.RefreshAsync(new RefreshRequest(refreshed.RefreshToken)));
    }

    [Fact]
    public async Task Refresh_expirado_e_recusado()
    {
        var login = await RegisterAndLoginAsync();
        _clock.Advance(TimeSpan.FromDays(8));

        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            _service.RefreshAsync(new RefreshRequest(login.RefreshToken)));
    }

    [Fact]
    public async Task Logout_revoga_o_refresh_token()
    {
        var login = await RegisterAndLoginAsync();

        await _service.LogoutAsync(new RefreshRequest(login.RefreshToken));

        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            _service.RefreshAsync(new RefreshRequest(login.RefreshToken)));
    }
}
