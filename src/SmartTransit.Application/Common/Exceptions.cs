namespace SmartTransit.Application.Common;

public class NotFoundException(string resource, object key)
    : Exception($"{resource} {key} não encontrado(a).")
{
    public string Resource { get; } = resource;
}

public class ConflictException(string message) : Exception(message);

public class AuthenticationFailedException(string message) : Exception(message);

public class IngestionOverloadedException() : Exception("Fila de posições cheia. Tente novamente em instantes.");
