using FastBip.DTOs.Auth;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace FastBip.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [EnableRateLimiting("auth")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginDTO loginDTO)
        {
            // Bad credentials throw InvalidCredentialsException, which the shared
            // middleware renders as 401 ProblemDetails.
            var tokens = await _authService.LoginAsync(loginDTO);
            return Ok(tokens);
        }

        // POST: api/Auth/refresh — exchange a refresh token for a fresh pair.
        [HttpPost("refresh")]
        [AllowAnonymous]
        public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequestDTO dto)
        {
            var tokens = await _authService.RefreshAsync(dto.RefreshToken);

            if (tokens is null)
            {
                return Unauthorized(new
                {
                    error = "Refresh token is invalid or expired. Sign in again."
                });
            }

            return Ok(tokens);
        }

        // POST: api/Auth/forgot-password — always answers the same, so nobody can
        // use it to learn which email addresses have accounts.
        [HttpPost("forgot-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDTO dto)
        {
            await _authService.RequestPasswordResetAsync(dto);

            return Ok(new
            {
                message = "If an account exists for that email, a reset link has been sent."
            });
        }

        // POST: api/Auth/reset-password — email + emailed token + new password.
        [HttpPost("reset-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDTO dto)
        {
            var result = await _authService.ResetPasswordAsync(dto);

            if (!result.Succeeded)
                return BadRequest(new { errors = result.Errors.Select(e => e.Description) });

            return Ok(new
            {
                message = "Password has been reset. Sign in with your new password."
            });
        }

        [HttpPost("register")]
        [AllowAnonymous]
        public async Task<IActionResult> Register([FromBody] RegisterDTO registerDTO)
        {
            var result = await _authService.RegisterAsync(registerDTO);

            if (!result.Succeeded)
                return BadRequest(new { errors = result.Errors.Select(e => e.Description) });

            return Ok(new { message = "Registration successful." });
        }

        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout(
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]
            RefreshTokenRequestDTO? dto = null)
        {
            // Extract the raw bearer token from the Authorization header
            var authHeader = Request.Headers.Authorization.ToString();
            if (string.IsNullOrWhiteSpace(authHeader) ||
                !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Unauthorized();
            }

            var token = authHeader["Bearer ".Length..].Trim();

            await _authService.LogoutAsync(token, dto?.RefreshToken);
            return Ok(new { message = "Logged out successfully." });
        }
    }
}