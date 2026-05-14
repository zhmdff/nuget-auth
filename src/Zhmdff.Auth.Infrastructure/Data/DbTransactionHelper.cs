using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public static class DbTransactionHelper
{
    public static async Task<T> ExecuteInTransactionAsync<T>(
        DbContext context,
        Func<Task<T>> action,
        Func<Exception, string>? errorFormatter = null,
        ILogger? logger = null) where T : Result, new()
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            var result = await action();
            if (result.Success)
            {
                await transaction.CommitAsync();
            }
            else
            {
                await transaction.RollbackAsync();
            }
            return result;
        }
        catch (Exception ex)
        {
            try
            {
                await transaction.RollbackAsync();
            }
            catch (Exception rbEx)
            {
                logger?.LogWarning(rbEx, "Transaction rollback failed after initial exception.");
            }

            var errorMessage = errorFormatter != null
                ? errorFormatter(ex)
                : "An internal error occurred during the database operation.";

            logger?.LogError(ex, "Database operation failed: {RealError}", ex.Message);

            var failure = new T();
            failure.Success = false;
            failure.ErrorMessage = errorMessage;
            return failure;
        }
    }
}