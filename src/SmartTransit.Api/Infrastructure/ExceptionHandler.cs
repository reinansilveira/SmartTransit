using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Common;

namespace SmartTransit.Api.Infrastructure;

/// <summary>Traduz exceções da aplicação em respostas Problem Details (RFC 9457).</summary>
internal sealed class ExceptionHandler(IProblemDetailsService problemDetails, ILogger<ExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Recurso não encontrado"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflito"),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "Regra de negócio violada"),
            AuthenticationFailedException => (StatusCodes.Status401Unauthorized, "Não autenticado"),
            IngestionOverloadedException => (StatusCodes.Status503ServiceUnavailable, "Serviço sobrecarregado"),
            BadHttpRequestException bad => (bad.StatusCode, "Requisição inválida"),
            _ => (StatusCodes.Status500InternalServerError, "Erro interno"),
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Erro não tratado em {Method} {Path}", context.Request.Method, context.Request.Path);

        if (exception is IngestionOverloadedException)
            context.Response.Headers.RetryAfter = "1";

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                // Mensagem de erro interno não vaza para o cliente.
                Detail = status == StatusCodes.Status500InternalServerError ? null : exception.Message,
            },
        });
    }
}
