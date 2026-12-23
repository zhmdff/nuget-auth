using Microsoft.Extensions.Options;
using OtpNet;

namespace Zhmdff.Auth;

public class MfaService<TUser> : IMfaService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly AuthServiceDependencies<TUser> _deps;
    private readonly IUserRepository<TUser> _userRepository;
    private readonly ITokenService<TUser> _tokenService;
    private readonly IUnitOfWork<TUser> _unitOfWork;
    private readonly JwtOptions _jwtOptions;
    private readonly AuthPackageOptions _options;
    private readonly IOneTimeTicketStore _tickets;

    // Codes for one user are checked one at a time, so guesses sent in parallel cannot outrun the counters.
    // shortcut: works inside one process, move the counters to an atomic database update when running several servers
    private static readonly SemaphoreSlim[] UserGates = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public MfaService(
        AuthServiceDependencies<TUser> deps,
        ITokenService<TUser> tokenService,
        IOneTimeTicketStore tickets)
    {
        _deps = deps;
        _userRepository = deps.UserRepository;
        _unitOfWork = deps.UnitOfWork;
        _options = deps.Options.Value;

        _tokenService = tokenService;
        _tickets = tickets;
        _jwtOptions = _options.Jwt;
    }

    public async Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || user.IsDeleted) return new TwoFactorSetupResult { Success = false, ErrorMessage = "User not found" };
        if (user.TwoFactorEnabled) return new TwoFactorSetupResult { Success = false, ErrorMessage = "Two-factor authentication is already on" };

        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        user.TwoFactorSecret = secretBase32;
        await _userRepository.UpdateAsync(user);
        await _unitOfWork.SaveChangesAsync();

        var issuer = _jwtOptions.Issuer ?? "Zhmdff.Auth";
        var account = user.Email ?? user.UserName ?? user.Id.ToString();
        var qrCodeUri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}?secret={secretBase32}&issuer={Uri.EscapeDataString(issuer)}";

        return new TwoFactorSetupResult { Success = true, SharedKey = secretBase32, QrCodeUri = qrCodeUri };
    }

    public async Task<AuthResult> EnableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || user.IsDeleted || !user.IsActive) return new AuthResult { Success = false, ErrorMessage = "User not found" };
        if (user.TwoFactorEnabled) return new AuthResult { Success = false, ErrorMessage = "Two-factor authentication is already on" };
        if (string.IsNullOrEmpty(user.TwoFactorSecret)) return new AuthResult { Success = false, ErrorMessage = "Two-factor authentication is not set up for this user" };
        if (!IsCorrectCode(user, code)) return new AuthResult { Success = false, ErrorMessage = "Invalid 2FA code" };

        user.TwoFactorEnabled = true;
        await _userRepository.UpdateAsync(user);
        await _unitOfWork.SaveChangesAsync();
        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
    }

    public Task<AuthResult> DisableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata) => OneAtATimeAsync(userId, async () =>
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || user.IsDeleted || !user.IsActive) return new AuthResult { Success = false, ErrorMessage = "User not found" };
        if (!user.TwoFactorEnabled) return new AuthResult { Success = false, ErrorMessage = "Two-factor authentication is not on" };
        if (_deps.LockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd };
        if (!IsCorrectCode(user, code))
        {
            await _deps.RecordFailedAttemptAsync(user, metadata, user.Email ?? user.UserName, "Consecutive failed 2FA codes");
            return new AuthResult { Success = false, ErrorMessage = "Invalid 2FA code" };
        }

        user.TwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        await _unitOfWork.SaveChangesAsync();
        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
    });

    public async Task<AuthResult> VerifyTwoFactorAsync(string mfaToken, string code, RequestMetadata metadata)
    {
        var expired = new AuthResult { Success = false, ErrorMessage = "The login attempt expired. Log in again." };

        var ticket = await _tickets.ReadAsync<MfaTicket>(MfaTicket.Purpose, mfaToken);
        if (ticket == null) return expired;

        return await OneAtATimeAsync(ticket.UserId, async () =>
        {
            // Read again: another request may have used the token while this one waited.
            ticket = await _tickets.ReadAsync<MfaTicket>(MfaTicket.Purpose, mfaToken);
            return ticket == null ? expired : await VerifyTicketAsync(ticket, mfaToken, code, metadata);
        });
    }

    /// <summary>Parallel guesses would otherwise all see the same number of failed attempts.</summary>
    private static async Task<AuthResult> OneAtATimeAsync(Guid userId, Func<Task<AuthResult>> action)
    {
        var gate = UserGates[(userId.GetHashCode() & int.MaxValue) % UserGates.Length];
        await gate.WaitAsync();
        try
        {
            return await action();
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<AuthResult> VerifyTicketAsync(MfaTicket ticket, string mfaToken, string code, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(ticket.UserId);
        if (user == null || user.IsDeleted || !user.TwoFactorEnabled || string.IsNullOrEmpty(user.TwoFactorSecret))
            return new AuthResult { Success = false, ErrorMessage = "User not found" };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = "Account is inactive", User = UserDto.FromUser(user, null) };
        if (_deps.LockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd, User = UserDto.FromUser(user, null) };

        if (IsCorrectCode(user, code))
        {
            await _tickets.RemoveAsync(MfaTicket.Purpose, mfaToken);
            _deps.LockoutPolicy.ResetAttempts(user);
            return await _tokenService.ProcessLoginAsync(user, metadata, "TwoFactorLogin");
        }

        ticket = ticket with { WrongCodes = ticket.WrongCodes + 1 };
        var remaining = ticket.ExpiresAt - DateTime.UtcNow;
        if (ticket.WrongCodes >= MfaTicket.MaxWrongCodes || remaining <= TimeSpan.Zero)
            await _tickets.RemoveAsync(MfaTicket.Purpose, mfaToken);
        else
            await _tickets.UpdateAsync(MfaTicket.Purpose, mfaToken, ticket, remaining);

        await _deps.RecordFailedAttemptAsync(user, metadata, user.Email ?? user.UserName, "Consecutive failed 2FA codes");
        return new AuthResult { Success = false, ErrorMessage = "Invalid 2FA code", User = UserDto.FromUser(user, null) };
    }

    private static bool IsCorrectCode(TUser user, string? code) =>
        !string.IsNullOrEmpty(code) && new Totp(Base32Encoding.ToBytes(user.TwoFactorSecret)).VerifyTotp(code, out _);
}
