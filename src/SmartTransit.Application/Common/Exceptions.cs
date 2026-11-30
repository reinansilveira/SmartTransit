namespace SmartTransit.Application.Common;

public class NotFoundException(string resource, object key)
    : Exception($"{resource} {key} não encontrado(a).")
{
    public string Resource { get; } = resource;
}

/// <summary>Conflito com o estado atual (duplicidade, recurso em uso). A API traduz para 409.</summary>
public class ConflictException(string message) : Exception(message);

/// <summary>Credenciais ou token inválidos. A API traduz para 401.</summary>
public class AuthenticationFailedException(string message) : Exception(message);

/// <summary>Fila de ingestão cheia. A API traduz para 503 com Retry-After.</summary>
public class IngestionOverloadedException() : Exception("Fila de posições cheia. Tente novamente em instantes.");
