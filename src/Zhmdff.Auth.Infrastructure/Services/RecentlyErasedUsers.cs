using System.Collections.Concurrent;

namespace Zhmdff.Auth;

/// <summary>
/// Audit entries wait in memory for a few seconds before they are stored. This list lets <see cref="AuditFlushService"/>
/// clear entries about a user whose account was deleted in the meantime.
/// </summary>
public class RecentlyErasedUsers
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(10);
    private readonly ConcurrentDictionary<Guid, (List<string> Identifiers, DateTime Until)> _users = new();

    public void Add(BaseAuthUser user)
    {
        foreach (var old in _users.Where(u => u.Value.Until < DateTime.UtcNow)) _users.TryRemove(old.Key, out _);
        _users[user.Id] = (IdentifiersOf(user), DateTime.UtcNow + KeepFor);
    }

    public void Remove(Guid userId) => _users.TryRemove(userId, out _);

    public void ClearIfErased(AuditLog log)
    {
        // An entry made after the deletion can be about a new account with the same email, so its time matters.
        if (_users.Any(u => log.Timestamp < u.Value.Until - KeepFor &&
                (log.UserId == u.Key || log.EntityId == u.Key.ToString() ||
                 (log.Identifier != null && u.Value.Identifiers.Contains(log.Identifier.Trim().ToUpperInvariant())))))
            Clear(log);
    }

    internal static void Clear(AuditLog log) => log.Identifier = log.IPAddress = log.UserAgent = log.AdditionalData = null;

    /// <summary>What the user may have typed to log in, in upper case.</summary>
    internal static List<string> IdentifiersOf(BaseAuthUser user) =>
        new[] { user.NormalizedEmail, user.NormalizedUserName, user.NormalizedPhoneNumber, user.PhoneNumber }
            .Where(i => !string.IsNullOrEmpty(i)).Select(i => i!.ToUpperInvariant()).Distinct().ToList();
}
