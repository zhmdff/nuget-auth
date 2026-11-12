using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
#if !NET7_0_OR_GREATER
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Primitives;
#endif

namespace Zhmdff.Auth;

internal static class EndpointGroupExtensions
{
#if NET7_0_OR_GREATER
    public static RouteGroupBuilder MapGroupCompat(this IEndpointRouteBuilder endpoints, string prefix)
        => endpoints.MapGroup(prefix);
#else
    public static EndpointGroup MapGroupCompat(this IEndpointRouteBuilder endpoints, string prefix)
        => new(endpoints, prefix);

    // MapPatch is net7+; same call sites on both TFMs.
    public static RouteHandlerBuilder MapPatch(this IEndpointRouteBuilder endpoints, string pattern, Delegate handler)
        => endpoints.MapMethods(pattern, new[] { "PATCH" }, handler);
#endif
}

#if !NET7_0_OR_GREATER
/// <summary>
/// net6 stand-in for ASP.NET Core 7's <c>MapGroup</c>: endpoints mapped through the group get the
/// prefix prepended and the group's conventions (WithMetadata, RequireAuthorization, ...) applied
/// before their own metadata, so endpoint-level metadata still wins.
/// </summary>
internal sealed class EndpointGroup : IEndpointRouteBuilder, IEndpointConventionBuilder
{
    private readonly IEndpointRouteBuilder _outer;
    private readonly List<Action<EndpointBuilder>> _conventions = new();

    public EndpointGroup(IEndpointRouteBuilder outer, string prefix)
    {
        _outer = outer;
        _outer.DataSources.Add(new GroupDataSource(this, RoutePatternFactory.Parse(prefix)));
    }

    public ICollection<EndpointDataSource> DataSources { get; } = new List<EndpointDataSource>();
    public IServiceProvider ServiceProvider => _outer.ServiceProvider;
    public IApplicationBuilder CreateApplicationBuilder() => _outer.CreateApplicationBuilder();
    public void Add(Action<EndpointBuilder> convention) => _conventions.Add(convention);

    private sealed class GroupDataSource : EndpointDataSource
    {
        private readonly EndpointGroup _group;
        private readonly RoutePattern _prefix;
        private IReadOnlyList<Endpoint>? _endpoints;

        public GroupDataSource(EndpointGroup group, RoutePattern prefix) { _group = group; _prefix = prefix; }

        public override IReadOnlyList<Endpoint> Endpoints => _endpoints ??= Build();

        public override IChangeToken GetChangeToken() => new CancellationChangeToken(CancellationToken.None);

        // RoutePatternFactory.Combine is net7+; prefixes here are static literals, so re-parsing the joined text is exact.
        private static RoutePattern Combine(RoutePattern prefix, RoutePattern pattern)
        {
            var tail = pattern.RawText?.TrimStart('/') ?? string.Empty;
            var head = prefix.RawText!.TrimEnd('/');
            return RoutePatternFactory.Parse(tail.Length == 0 ? head : head + "/" + tail);
        }

        private IReadOnlyList<Endpoint> Build()
        {
            var result = new List<Endpoint>();
            foreach (var source in _group.DataSources)
            {
                foreach (var endpoint in source.Endpoints)
                {
                    if (endpoint is not RouteEndpoint re) { result.Add(endpoint); continue; }

                    var builder = new RouteEndpointBuilder(
                        re.RequestDelegate!, Combine(_prefix, re.RoutePattern), re.Order)
                    { DisplayName = re.DisplayName };
                    foreach (var convention in _group._conventions) convention(builder);
                    foreach (var metadata in re.Metadata) builder.Metadata.Add(metadata);
                    result.Add(builder.Build());
                }
            }
            return result;
        }
    }
}
#endif
