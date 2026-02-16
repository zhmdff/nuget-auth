using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;

namespace AuthPackage.Infrastructure.Strategies;

public class DefaultAuthEventHandler : IAuthEventHandler
{
    public Task OnLoginSuccessAsync(BaseAuthUser user) => Task.CompletedTask;
    public Task OnLoginFailureAsync(string identifier, string reason) => Task.CompletedTask;
    public Task OnUserCreatedAsync(BaseAuthUser user) => Task.CompletedTask;
}
