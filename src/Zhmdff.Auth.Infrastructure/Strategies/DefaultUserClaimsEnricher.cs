

using System.Security.Claims;

namespace Zhmdff.Auth;

public class DefaultUserClaimsEnricher : IUserClaimsEnricher
{
    public Task<IEnumerable<Claim>> EnrichAsync(BaseAuthUser user)
    {
        // Default: no extra claims; override to add custom claims per project
        return Task.FromResult(Enumerable.Empty<Claim>());
    }
}
