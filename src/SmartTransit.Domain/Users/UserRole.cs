namespace SmartTransit.Domain.Users;

public enum UserRole
{
    /// <summary>Usuário do app: só consulta.</summary>
    Passenger,

    /// <summary>Equipamento embarcado que envia posições.</summary>
    Tracker,

    /// <summary>Operador: cadastra linhas, paradas, veículos e importa GTFS.</summary>
    Admin,
}
