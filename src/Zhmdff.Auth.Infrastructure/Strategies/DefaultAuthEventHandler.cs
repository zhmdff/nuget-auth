

using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class DefaultAuthEventHandler : IAuthEventHandler
{
    private readonly ILogger<DefaultAuthEventHandler> _logger;

    public DefaultAuthEventHandler(ILogger<DefaultAuthEventHandler> logger)
    {
        _logger = logger;
    }

    public Task OnLoginSuccessAsync(BaseAuthUser user)
    {
        _logger.LogInformation("User {UserId} logged in successfully.", user.Id);
        return Task.CompletedTask;
    }

    public Task OnLoginFailureAsync(string identifier, string reason)
    {
        _logger.LogWarning("Login attempt failed for identifier '{Identifier}': {Reason}.", identifier, reason);
        return Task.CompletedTask;
    }

    public Task OnUserCreatedAsync(BaseAuthUser user)
    {
        _logger.LogInformation("New user created with Id {UserId}.", user.Id);
        return Task.CompletedTask;
    }

    public Task OnPasswordChangedAsync(BaseAuthUser user)
    {
        _logger.LogInformation("Password changed for user {UserId}.", user.Id);
        return Task.CompletedTask;
    }

    public Task OnRoleAssignedAsync(BaseAuthUser user, string roleName)
    {
        _logger.LogInformation("Role '{Role}' assigned to user {UserId}.", roleName, user.Id);
        return Task.CompletedTask;
    }

    public Task OnAccountLockedAsync(BaseAuthUser user)
    {
        _logger.LogWarning("Account locked for user {UserId} until {LockoutEnd}.", user.Id, user.LockoutEnd);
        return Task.CompletedTask;
    }

    public Task OnUserDeletedAsync(BaseAuthUser user)
    {
        _logger.LogInformation("User {UserId} deleted their account.", user.Id);
        return Task.CompletedTask;
    }

    public Task OnEmergencyAccessUsedAsync(string ipAddress)
    {
        _logger.LogCritical("[EMERGENCY ACCESS] Emergency access token issued from IP {IPAddress}.", ipAddress);
        return Task.CompletedTask;
    }
}
