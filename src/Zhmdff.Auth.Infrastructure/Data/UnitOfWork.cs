using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class UnitOfWork<TUser, TContext> : IUnitOfWork<TUser> 
    where TUser : BaseAuthUser, new()
    where TContext : AuthDbContext<TUser>
{
    private readonly TContext _context;
    private readonly ILogger<UnitOfWork<TUser, TContext>> _logger;

    public UnitOfWork(TContext context, ILogger<UnitOfWork<TUser, TContext>> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }


    public async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, Func<Exception, string>? errorFormatter = null) where T : Result, new()
    {
        return await DbTransactionHelper.ExecuteInTransactionAsync(_context, action, errorFormatter, _logger);
    }
}
