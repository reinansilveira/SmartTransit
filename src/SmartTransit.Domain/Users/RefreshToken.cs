namespace SmartTransit.Domain.Users;

/// <summary>
/// Refresh token com rotação: cada uso gera um novo e revoga o anterior.
/// Só o hash é guardado, então um vazamento do banco não entrega tokens válidos.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public Guid? ReplacedById { get; private set; }

    private RefreshToken() { }

    public RefreshToken(Guid userId, string tokenHash, DateTimeOffset createdAt, TimeSpan lifetime)
    {
        Id = Guid.CreateVersion7(createdAt);
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = createdAt + lifetime;
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>Um token revogado que já foi substituído e aparece de novo indica roubo.</summary>
    public bool WasRotated => ReplacedById is not null;

    public void Revoke(DateTimeOffset now, Guid? replacedById = null)
    {
        RevokedAt ??= now;
        ReplacedById ??= replacedById;
    }
}
