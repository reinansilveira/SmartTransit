namespace SmartTransit.Domain.Common;

/// <summary>Violação de uma regra de negócio. A API traduz para 400/422.</summary>
public class DomainException(string message) : Exception(message);
