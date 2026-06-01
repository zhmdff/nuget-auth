using System.Security.Claims;

namespace Zhmdff.Auth;

public class DefaultClaimsTransformer : IClaimsTransformer
{
    public IEnumerable<Claim> Transform(BaseAuthUser user, List<Claim> baseClaims)
        => baseClaims;
}
