using AuthPackage.Entities;
using AuthPackage.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using AuthPackage.Options;
using Microsoft.Extensions.Options;

namespace AuthPackage.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController<TUser> : ControllerBase where TUser : BaseUser, new()
    {
        private readonly IAuthService<TUser> _authService;
        private readonly CookieSettings _cookieSettings;

        public AuthController(IAuthService<TUser> authService, IOptions<AuthPackageOptions> options)
        {
            _authService = authService;
            _cookieSettings = options.Value.CookieSettings;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var userAgent = Request.Headers["User-Agent"].ToString();
            var country = Request.Headers["CF-IPCountry"].FirstOrDefault() ?? "Unknown";

            var result = await _authService.RegisterAsync(
                request.Identifier,
                request.Password,
                request.FullName,
                ipAddress,
                userAgent,
                country,
                request.AdditionalData
            );

            if (!result.Success)
                return BadRequest(new { message = result.ErrorMessage });

            SetRefreshTokenCookie(result.RefreshToken!);

            return Ok(new { AccessToken = result.AccessToken });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var userAgent = Request.Headers["User-Agent"].ToString();
            var country = Request.Headers["CF-IPCountry"].FirstOrDefault() ?? "Unknown";

            var result = await _authService.LoginAsync(
                request.Identifier,
                request.Password,
                ipAddress,
                userAgent,
                country
            );

            if (!result.Success)
                return Unauthorized(new { message = result.ErrorMessage });

            SetRefreshTokenCookie(result.RefreshToken!);

            return Ok(new { AccessToken = result.AccessToken });
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh()
        {
            if (!Request.Cookies.TryGetValue(_cookieSettings.CookieName, out var refreshToken))
                return Unauthorized(new { message = "Refresh token missing" });

            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var userAgent = Request.Headers["User-Agent"].ToString();
            var country = Request.Headers["CF-IPCountry"].FirstOrDefault() ?? "Unknown";

            var result = await _authService.RefreshTokenAsync(
                refreshToken,
                ipAddress,
                userAgent,
                country
            );

            if (!result.Success)
                return Unauthorized(new { message = result.ErrorMessage });

            SetRefreshTokenCookie(result.RefreshToken!);

            return Ok(new { AccessToken = result.AccessToken });
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            if (Request.Cookies.TryGetValue(_cookieSettings.CookieName, out var refreshToken))
            {
                await _authService.LogoutAsync(refreshToken);
                DeleteRefreshTokenCookie();
            }

            return Ok(new { message = "Logged out successfully" });
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            var result = await _authService.ForgotPasswordAsync(request.Identifier);
            
            // Always return success to prevent user enumeration
            return Ok(new { message = "If the account exists, a password reset link has been sent." });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            var result = await _authService.ResetPasswordAsync(request.Token, request.NewPassword);

            if (!result)
                return BadRequest(new { message = "Invalid or expired reset token" });

            return Ok(new { message = "Password reset successfully" });
        }

        [Authorize]
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (userIdClaim == null)
                return Unauthorized();

            var userId = int.Parse(userIdClaim.Value);
            var result = await _authService.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword);

            if (!result)
                return BadRequest(new { message = "Current password is incorrect" });

            return Ok(new { message = "Password changed successfully" });
        }

        private void SetRefreshTokenCookie(string refreshToken)
        {
            var cookieOptions = new CookieOptions
            {
                HttpOnly = _cookieSettings.HttpOnly,
                Secure = _cookieSettings.Secure,
                SameSite = _cookieSettings.SameSite switch
                {
                    "Strict" => SameSiteMode.Strict,
                    "Lax" => SameSiteMode.Lax,
                    "None" => SameSiteMode.None,
                    _ => SameSiteMode.None
                },
                Expires = DateTimeOffset.UtcNow.AddDays(7),
                Path = _cookieSettings.Path,
                IsEssential = _cookieSettings.IsEssential
            };

            Response.Cookies.Append(_cookieSettings.CookieName, refreshToken, cookieOptions);
        }

        private void DeleteRefreshTokenCookie()
        {
            Response.Cookies.Delete(_cookieSettings.CookieName, new CookieOptions
            {
                HttpOnly = _cookieSettings.HttpOnly,
                Secure = _cookieSettings.Secure,
                SameSite = _cookieSettings.SameSite switch
                {
                    "Strict" => SameSiteMode.Strict,
                    "Lax" => SameSiteMode.Lax,
                    "None" => SameSiteMode.None,
                    _ => SameSiteMode.None
                },
                Path = _cookieSettings.Path
            });
        }
    }

    // Request DTOs
    public class RegisterRequest
    {
        public string Identifier { get; set; } = string.Empty; // Email, Username, or Phone
        public string Password { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public Dictionary<string, object>? AdditionalData { get; set; }
    }

    public class LoginRequest
    {
        public string Identifier { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class ForgotPasswordRequest
    {
        public string Identifier { get; set; } = string.Empty;
    }

    public class ResetPasswordRequest
    {
        public string Token { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class ChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }
}
