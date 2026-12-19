using System.Diagnostics;

namespace Zhmdff.Auth;

/// <summary>Timing spans for hosts to observe (ActivitySource <c>Zhmdff.Auth</c>). No listener, no cost.</summary>
internal static class AuthActivities
{
    private static readonly ActivitySource Source = new("Zhmdff.Auth");

    public static Activity? Start(string name) => Source.StartActivity(name);
}
