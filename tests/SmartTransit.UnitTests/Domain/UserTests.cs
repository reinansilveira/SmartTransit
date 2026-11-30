using SmartTransit.Domain.Common;
using SmartTransit.Domain.Users;

namespace SmartTransit.UnitTests.Domain;

public class UserTests
{
    [Fact]
    public void Normaliza_email_para_minusculas_sem_espacos()
    {
        var user = new User("Ana", "  Ana@Exemplo.COM ", "hash", UserRole.Passenger, DateTimeOffset.UtcNow);

        Assert.Equal("ana@exemplo.com", user.Email);
    }

    [Theory]
    [InlineData("sem-arroba")]
    [InlineData("Nome <ana@exemplo.com>")]
    [InlineData("")]
    public void Rejeita_email_invalido(string email)
    {
        Assert.Throws<DomainException>(() => User.NormalizeEmail(email));
    }

    [Fact]
    public void Refresh_token_expira_e_pode_ser_revogado()
    {
        var now = DateTimeOffset.UtcNow;
        var token = new RefreshToken(Guid.NewGuid(), "hash", now, TimeSpan.FromDays(1));

        Assert.True(token.IsActive(now));
        Assert.False(token.IsActive(now.AddDays(2)));

        var replacement = Guid.NewGuid();
        token.Revoke(now, replacement);

        Assert.False(token.IsActive(now));
        Assert.True(token.WasRotated);
        Assert.Equal(replacement, token.ReplacedById);
    }
}
