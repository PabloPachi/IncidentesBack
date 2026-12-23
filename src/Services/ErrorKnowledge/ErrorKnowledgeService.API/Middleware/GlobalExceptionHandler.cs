using ErrorKnowledgeService.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
namespace ErrorKnowledgeService.API.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception error, CancellationToken cancellationToken)
    {
        var (status, detail) = error switch
        {
            SharedKernel.ForbiddenException => (403, error.Message),
            InvalidOperationException => (409, error.Message),
            DomainException => (409, error.Message),
            KeyNotFoundException => (404, error.Message),
            ArgumentException => (400, error.Message),
            SqlException { Number: >= 50001 and <= 50029 } => (409, error.Message),
            SqlException { Number: 2601 or 2627 } => (409, "Ya existe un registro con esa clave."),
            SqlException { Number: 547 } => (409, "El registro asociado no existe o tiene dependencias."),
            _ => (0, "")
        };
        if (status == 0) { logger.LogError(error, "Error no controlado"); return false; }
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails { Status=status,
            Title="Solicitud rechazada", Detail=detail, Instance=context.Request.Path }, cancellationToken);
        return true;
    }
}
