using IdentityService.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace IdentityService.API.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            DomainException => (StatusCodes.Status400BadRequest, "Datos inválidos"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Datos inválidos"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "No autorizado"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflicto"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "No encontrado"),
            _ => (0, string.Empty)
        };

        if (status == 0)
        {
            logger.LogError(exception, "Error no controlado durante la solicitud");
            return false;
        }

        logger.LogWarning(exception, "Solicitud rechazada con {StatusCode}", status);
        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = title,
            Instance = httpContext.Request.Path
        }, cancellationToken);
        return true;
    }
}
