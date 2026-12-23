using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class AccountDeletionService<TUser> where TUser : BaseAuthUser, new()
{
    private static readonly TimeSpan AppleTimeout = TimeSpan.FromSeconds(10);

    private readonly AuthServiceDependencies<TUser> _deps;
    private readonly ISocialTokenVerifier _socialTokens;
    private readonly AppleTokenClient _appleClient;
    private readonly RecentlyErasedUsers _erasedUsers;
    private readonly ILogger<AccountDeletionService<TUser>> _logger;

    public AccountDeletionService(
        AuthServiceDependencies<TUser> deps,
        ISocialTokenVerifier socialTokens,
        AppleTokenClient appleClient,
        RecentlyErasedUsers erasedUsers,
        ILogger<AccountDeletionService<TUser>> logger)
    {
        _deps = deps;
        _socialTokens = socialTokens;
        _appleClient = appleClient;
        _erasedUsers = erasedUsers;
        _logger = logger;
    }

    public async Task<AuthResult> DeleteAsync(Guid userId, AccountDeletionProof proof, RequestMetadata metadata)
    {
        var user = await _deps.UserRepository.GetByIdAsync(userId);
        if (user == null || user.IsDeleted) return Failure("User not found");
        if (!user.IsActive) return Failure("Account is inactive");
        if (_deps.LockoutPolicy.IsLockedOut(user))
            return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd };

        var refused = user.HasPassword ? await CheckPasswordAsync(user, proof, metadata) : await CheckSocialLoginAsync(user, proof);
        if (refused != null)
        {
            await _deps.AuditLogger.LogAsync("AccountDeleted", false, "User", user.Id.ToString(), refused.ErrorMessage, user.Id, metadata.IpAddress, metadata.UserAgent);
            return refused;
        }

        await RevokeAppleAsync(user);

        _erasedUsers.Add(user);
        var result = await _deps.UnitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await _deps.UserRepository.EraseAsync(user);
            await _deps.UnitOfWork.SaveChangesAsync();
            return new AuthResult { Success = true };
        }, _ => "The account could not be deleted");
        if (!result.Success)
        {
            _erasedUsers.Remove(user.Id);
            return result;
        }

        await _deps.AuditLogger.LogAsync("AccountDeleted", true, "User", user.Id.ToString(), null, user.Id);
        try
        {
            await _deps.EventHandler.OnUserDeletedAsync(user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OnUserDeletedAsync failed for user {UserId}. The account is deleted, but the app may still hold data about it", user.Id);
        }
        return result;
    }

    private static AuthResult Failure(string message) => new() { Success = false, ErrorMessage = message };

    private async Task<AuthResult?> CheckPasswordAsync(TUser user, AccountDeletionProof proof, RequestMetadata metadata)
    {
        if (string.IsNullOrEmpty(proof.Password)) return Failure("The password is required");
        if (_deps.PasswordHasher.VerifyPassword(proof.Password, user.PasswordHash)) return null;

        await _deps.RecordFailedAttemptAsync(user, metadata, user.Email ?? user.UserName, "Consecutive failed account deletions");
        return Failure("The password is incorrect");
    }

    private async Task<AuthResult?> CheckSocialLoginAsync(TUser user, AccountDeletionProof proof)
    {
        var social = proof.Apple != null ? await _socialTokens.VerifyAppleAsync(proof.Apple) : await _socialTokens.VerifyGoogleAsync(proof.GoogleIdToken);
        var account = social == null
            ? null
            : user.SocialAccounts.FirstOrDefault(a => a.Provider == social.Provider && a.ProviderUserId == social.ProviderUserId);
        if (account == null) return Failure("Log in again with the linked Google or Apple account");

        if (social!.ProtectedRefreshToken != null)
            (account.ProviderRefreshToken, account.ProviderClientId) = (social.ProtectedRefreshToken, social.ClientId);
        return null;
    }

    private async Task RevokeAppleAsync(TUser user)
    {
        foreach (var account in user.SocialAccounts.Where(a => a.Provider == "Apple"))
        {
            try
            {
                if (account.ProviderRefreshToken == null || account.ProviderClientId == null)
                    _logger.LogWarning("No Apple token is stored for user {UserId}, so their Apple login cannot be revoked", user.Id);
                else
                    await _appleClient.RevokeAsync(account.ProviderRefreshToken, account.ProviderClientId).WaitAsync(AppleTimeout);
            }
            catch (Exception ex)
            {
                // The user asked for deletion, so it must not depend on Apple answering.
                _logger.LogError(ex, "Could not revoke the Apple login of user {UserId}", user.Id);
            }
        }
    }
}
