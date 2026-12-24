using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShiftSwap.Domain;

namespace ShiftSwap.Api.Errors;

/// <summary>The one place where expected failures become HTTP statuses.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, title, detail) = exception switch
        {
            InvalidInputException e => (400, "Invalid input", e.Message),
            NotAllowedException e => (403, "Not allowed", e.Message),
            NotFoundException e => (404, "Not found", e.Message),
            RulesBrokenException e => (409, "Scheduling rules broken", e.Message),
            ConflictException e => (409, "Conflict", e.Message),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
                => (409, "Conflict", "Someone else just made a change that conflicts with this one. Reload and try again."),
            _ => default,
        };
        if (status == 0) return false; // unexpected: logged and returned as a plain 500

        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        if (exception is RulesBrokenException broken)
            problem.Extensions["violations"] = broken.Violations;

        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new() { HttpContext = http, ProblemDetails = problem, Exception = exception });
    }
}
