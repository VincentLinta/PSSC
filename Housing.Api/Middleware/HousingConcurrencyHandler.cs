using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Housing.Api.Middleware;

internal sealed partial class HousingConcurrencyHandler(ILogger<HousingConcurrencyHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DbUpdateConcurrencyException and not (DbUpdateException
            { InnerException: SqlException { Number: 2601 or 2627 or 1205 } }) and not SqlException { Number: 1205 })
        {
            return false;
        }

        LogConflict(logger, exception);
        await TypedResults.Problem(statusCode: StatusCodes.Status409Conflict,
            title: "Housing data changed or already exists",
            detail: "Reload the current state before retrying the command.").ExecuteAsync(context);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A concurrent housing write was rejected.")]
    private static partial void LogConflict(ILogger logger, Exception exception);
}
