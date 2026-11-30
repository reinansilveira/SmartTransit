using System.Net.Mail;
using SmartTransit.Domain.Common;

namespace SmartTransit.Domain.Users;

public class User
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private User() { }

    public User(string name, string email, string passwordHash, UserRole role, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7(createdAt);
        Name = Guard.NotBlank(name, "Nome", 120);
        Email = NormalizeEmail(email);
        PasswordHash = Guard.NotBlank(passwordHash, "Senha", 200);
        Role = role;
        CreatedAt = createdAt;
    }

    public static string NormalizeEmail(string email)
    {
        var normalized = Guard.NotBlank(email, "E-mail", 254).ToLowerInvariant();
        if (!MailAddress.TryCreate(normalized, out var parsed) || parsed.Address != normalized)
            throw new DomainException("E-mail inválido.");
        return normalized;
    }
}
