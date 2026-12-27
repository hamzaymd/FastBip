using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Runtime.CompilerServices;

namespace FastBip.Services
{
    public class AuthService : IAuthService
    {
        /// <summary>Length of the self-service trial every new workspace starts on.</summary>
        private const int TrialDays = 14;

        private readonly UserManager<AppUser> _userManager;
        private readonly SignInManager<AppUser> _signInManager;
        private readonly IJWTService _jwtTokenService;
        private readonly ITokenBlacklistService _blacklist;
        private readonly IRefreshTokenService _refreshTokens;
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _email;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AuthService> _logger;

        /// <summary>One reset email per account per minute; in-memory, single instance.</summary>
        private static readonly ConcurrentDictionary<string, DateTime> ResetRequests = new();

        public AuthService(
            UserManager<AppUser> userManager,
            SignInManager<AppUser> signInManager,
            IJWTService jwtTokenService,
            ITokenBlacklistService blacklist,
            IRefreshTokenService refreshTokens,
            ApplicationDbContext context,
            IEmailService email,
            IConfiguration configuration,
            ILogger<AuthService> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _jwtTokenService = jwtTokenService;
            _blacklist = blacklist;
            _refreshTokens = refreshTokens;
            _context = context;
            _email = email;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<IdentityResult> RegisterAsync(RegisterDTO registerDTO)
        {
            // Workspace names are unique. Checking before the account is created
            // turns a raw constraint violation into a 400 the user can act on, and
            // never leaves an account behind without a workspace.
            var workspaceName = WorkspaceName(registerDTO);

            if (await _context.Tenants.AnyAsync(tenant => tenant.Name == workspaceName))
            {
                throw new BadRequestException(
                    "A workspace with that name already exists. Choose another business name.");
            }

            var user = new AppUser
            {
                UserName = registerDTO.Username,
                Email = registerDTO.Email,
                FirstName = registerDTO.FirstName,
                LastName = registerDTO.LastName,
            };

            var result = await _userManager.CreateAsync(user, registerDTO.Password);
            if (!result.Succeeded)
                return result;

            // Signup is the start of a workspace, not just an account: a user who
            // lands in the app without a tenant cannot create stores, and every
            // screen would have to special-case the empty state. The trial tenant
            // is written together with the owner link (same DbContext, one save).
            var now = DateTime.UtcNow;

            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = workspaceName,
                Plan = TenantPlan.Trial,
                Status = SubscriptionStatus.Trialing,
                TrialEndsAt = now.AddDays(TrialDays),
                CreatedAt = now
            };

            try
            {
                var roleResult = await _userManager.AddToRoleAsync(user, "Client");
                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(user);
                    return roleResult;
                }

                _context.Tenants.Add(tenant);
                user.TenantId = tenant.Id;

                var attach = await _userManager.UpdateAsync(user);
                if (!attach.Succeeded)
                {
                    await _userManager.DeleteAsync(user);
                    return attach;
                }
            }
            catch (DbUpdateException)
            {
                // Two signups picked the same workspace name at the same moment:
                // the unique index decides, and the loser gets the same 400 as the
                // sequential check above instead of a 500.
                var entry = _context.Entry(tenant);
                if (entry.State == EntityState.Added) entry.State = EntityState.Detached;

                await _userManager.DeleteAsync(user);

                throw new BadRequestException(
                    "A workspace with that name already exists. Choose another business name.");
            }
            catch
            {
                // A role that was never seeded, or any other failure, must not
                // leave an account behind without a workspace.
                var entry = _context.Entry(tenant);
                if (entry.State == EntityState.Added) entry.State = EntityState.Detached;

                await _userManager.DeleteAsync(user);
                throw;
            }

            return IdentityResult.Success;
        }

        /// <summary>Business name when given, otherwise a workspace named after the owner.</summary>
        private static string WorkspaceName(RegisterDTO registerDTO)
        {
            var business = registerDTO.BusinessName?.Trim();
            if (!string.IsNullOrEmpty(business))
                return business;

            var owner = $"{registerDTO.FirstName} {registerDTO.LastName}".Trim();
            if (string.IsNullOrEmpty(owner))
                owner = registerDTO.Username.Trim();

            return $"{owner}'s business";
        }

        public async Task<AuthTokensDTO> LoginAsync(LoginDTO loginDTO)
        {
            if (string.IsNullOrWhiteSpace(loginDTO.Email) &&
                string.IsNullOrWhiteSpace(loginDTO.Username))
            {
                throw new InvalidCredentialsException("Email or username is required.");
            }

            if (!string.IsNullOrWhiteSpace(loginDTO.Email) &&
                !string.IsNullOrWhiteSpace(loginDTO.Username))
            {
                throw new InvalidCredentialsException("Provide only one identifier.");
            }

            var email = loginDTO.Email?.Trim();
            var username = loginDTO.Username?.Trim();

            AppUser? user = !string.IsNullOrWhiteSpace(email)
                ? await FindByEmailAsync(email)
                : await FindByUsernameAsync(username!);

            if (user is null)
                throw new InvalidCredentialsException("Invalid credentials.");

            var result = await _signInManager.CheckPasswordSignInAsync(
                user, loginDTO.Password, lockoutOnFailure: true);

            // Check the password first so an anonymous caller cannot learn that an
            // address belongs to a banned account without knowing its password.
            if (!result.Succeeded)
                throw new InvalidCredentialsException("Invalid credentials.");

            if (user.IsDeactivated)
                throw new InvalidCredentialsException("This account has been banned.");

            // No write here: signing in is a read, and a save per login put a
            // row lock on the hot path for a flag nothing reads.

            var accessToken = await _jwtTokenService.GenerateTokenAsync(user);
            var refreshToken = await _refreshTokens.GenerateRefreshTokenAsync(user);

            return new AuthTokensDTO
            {
                Token = accessToken,
                RefreshToken = refreshToken
            };
        }

        /// <summary>
        /// Email sign-in that also copes with accounts whose email was written
        /// straight into the database (an import, or the old progressive-sync
        /// tool) without Identity's normalised copy. The normalised column is
        /// repaired on the way in so the next sign-in is a plain index lookup.
        /// </summary>
        private async Task<AppUser?> FindByEmailAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);

            if (user is null)
            {
                var lowered = email.ToLowerInvariant();

                user = await _context.Users.FirstOrDefaultAsync(candidate =>
                    candidate.Email != null && candidate.Email.ToLower() == lowered);

                if (user is not null && string.IsNullOrEmpty(user.NormalizedEmail))
                {
                    user.NormalizedEmail = _userManager.NormalizeEmail(email);
                    await _context.SaveChangesAsync();
                }
            }

            // Some accounts are created with the address as their sign-in name.
            return user ?? await _userManager.FindByNameAsync(email);
        }

        /// <summary>Username sign-in, falling back to the email when one was typed.</summary>
        private async Task<AppUser?> FindByUsernameAsync(string identifier) =>
            await _userManager.FindByNameAsync(identifier)
            ?? await FindByEmailAsync(identifier);

        public async Task<AuthTokensDTO?> RefreshAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return null;

            var user = await _refreshTokens.GetUserAsync(refreshToken);

            if (user is null || user.IsDeactivated)
                return null;

            if (!await _refreshTokens.ValidateRefreshTokenAsync(refreshToken, user))
                return null;

            // Rotation: the presented token is single-use. Consume it atomically
            // before issuing anything, so a concurrent replay of the same token
            // loses and cannot mint a second session.
            if (!await _refreshTokens.TryConsumeRefreshTokenAsync(refreshToken, user.Id))
                return null;

            var accessToken = await _jwtTokenService.GenerateTokenAsync(user);
            var newRefreshToken = await _refreshTokens.GenerateRefreshTokenAsync(user);

            return new AuthTokensDTO
            {
                Token = accessToken,
                RefreshToken = newRefreshToken
            };
        }

        public async Task RequestPasswordResetAsync(ForgotPasswordDTO dto)
        {
            if (!_email.IsConfigured)
            {
                throw new ServiceUnavailableException(
                    "Email sending is not configured on the server.");
            }

            var user = await FindByEmailAsync(dto.Email.Trim());

            // Unknown, deactivated or throttled accounts get the same success
            // answer, so the endpoint cannot reveal which emails have accounts.
            if (user is null || user.IsDeactivated || string.IsNullOrWhiteSpace(user.Email))
                return;

            var now = DateTime.UtcNow;

            if (ResetRequests.TryGetValue(user.Id, out var lastSent)
                && now - lastSent < TimeSpan.FromSeconds(60))
            {
                return;
            }

            ResetRequests[user.Id] = now;

            // Prune old entries now and then; the map only holds recent requesters.
            if (ResetRequests.Count > 1000)
            {
                foreach (var entry in ResetRequests)
                {
                    if (now - entry.Value > TimeSpan.FromMinutes(10))
                        ResetRequests.TryRemove(entry.Key, out _);
                }
            }

            var frontendUrl = _configuration["Frontend:BaseUrl"]?.TrimEnd('/');

            if (string.IsNullOrWhiteSpace(frontendUrl))
                throw new InvalidOperationException("Frontend:BaseUrl is not configured.");

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var link =
                $"{frontendUrl}/reset-password?email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(token)}";

            try
            {
                await _email.SendAsync(
                    PasswordResetEmail.Build(user.Email, link, dto.Language));
            }
            catch (Exception exception)
            {
                // Do not reveal whether the account exists. The operator sees the
                // failure in the log; the user can ask for another link.
                _logger.LogError(
                    exception,
                    "Could not send the password reset email for user {UserId}.",
                    user.Id);
            }
        }

        public async Task<IdentityResult> ResetPasswordAsync(ResetPasswordDTO dto)
        {
            var user = await FindByEmailAsync(dto.Email.Trim());

            if (user is null || user.IsDeactivated)
                return InvalidResetLink();

            var result = await _userManager.ResetPasswordAsync(
                user, dto.Token, dto.NewPassword);

            if (!result.Succeeded)
            {
                // Wrong or expired links get one message for every account. Only
                // password-policy failures are passed through.
                var passwordProblem = result.Errors.Any(error =>
                    error.Code.StartsWith("Password", StringComparison.Ordinal));

                return passwordProblem ? result : InvalidResetLink();
            }

            // A forgotten password often comes with a locked account and old
            // sessions: clear the lockout and end every existing session.
            await _userManager.ResetAccessFailedCountAsync(user);
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _refreshTokens.RevokeAllRefreshTokensAsync(user.Id);

            // Bump the per-user version so access tokens issued before the reset
            // are rejected on their next request, not only refresh tokens.
            await _context.Users
                .Where(candidate => candidate.Id == user.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    candidate => candidate.AccessTokenVersion,
                    candidate => candidate.AccessTokenVersion + 1));

            return result;
        }

        private static IdentityResult InvalidResetLink() =>
            IdentityResult.Failed(new IdentityError
            {
                Code = "InvalidToken",
                Description = "This reset link is invalid or has expired. Request a new one."
            });

        public async Task LogoutAsync(string token, string? refreshToken = null)
        {
            var handler = new JwtSecurityTokenHandler();
            if (!handler.CanReadToken(token))
                return;

            var jwt = handler.ReadJwtToken(token);

            var jti = jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Jti)?.Value;
            if (jti is not null)
            {
                _blacklist.Blacklist(jti, jwt.ValidTo);
            }

            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                await _refreshTokens.RevokeRefreshTokenAsync(refreshToken);
            }

            // No-op for JWT, but harmless if cookie auth is ever enabled
            await _signInManager.SignOutAsync();
        }

    }
}