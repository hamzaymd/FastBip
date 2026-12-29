using FastBip.DTOs.Users;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace FastBip.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    // GET: api/User/getUsers
    [HttpGet("getUsers")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<List<UserResponseDTO>>> GetListUsersAsync()
    {
        var users = await _userService.GetListUsersAsync();
        return Ok(users);
    }

    // GET: api/User/{id}
    [HttpGet("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserResponseDTO>> GetUserByIdAsync(string id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user is null)
            return NotFound(new { message = "User not found." });

        return Ok(user);
    }

    // POST: api/User — admin creates an account with a role and an optional business.
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserResponseDTO>> CreateUserAsync([FromBody] CreateUserDTO dto)
    {
        var (user, error) = await _userService.CreateUserAsync(dto);

        if (error is not null)
            return BadRequest(new { errors = error.Errors.Select(e => e.Description) });

        if (user is null)
            return BadRequest(new { message = "User not created: role or business not found." });

        return StatusCode(StatusCodes.Status201Created, user);
    }

    // PUT: api/User/updateProfile — staff (employees) have no profile page.
    [HttpPut("updateProfile")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<ActionResult<UserResponseDTO>> UpdateMyProfile(
        [FromBody] UpdateProfileDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var user = await _userService.UpdateProfileAsync(userId, dto);
        return user is null
            ? BadRequest(new { message = "Profile update failed." })
            : Ok(user);
    }

    // PUT: api/User/{id}/updateProfile
    [HttpPut("{id}/updateProfile")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserResponseDTO>> UpdateProfileById(
        string id, [FromBody] UpdateProfileDTO dto)
    {
        var user = await _userService.UpdateProfileAsync(id, dto);
        return user is null ? NotFound() : Ok(user);
    }

    // PUT: api/User/changePassword — every signed-in role, including staff,
    // because employees change their temporary password from the Orders page.
    [HttpPut("changePassword")]
    public async Task<IActionResult> ChangePasswordAsync([FromBody] ChangePasswordDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var result = await _userService.ChangePasswordAsync(userId, dto);
        return result
            ? Ok(new { message = "Password changed successfully." })
            : BadRequest(new { message = "Password change failed." });
    }

    // PUT: api/User/deactivate/{id}   ← ADMIN ONLY (was Admin,Client)
    [HttpPut("deactivate/{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeactivateUserAsync(string id)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id)
            return BadRequest(new { message = "You cannot deactivate your own account." });

        var result = await _userService.DeactivateUserAsync(id);
        return result
            ? Ok(new { message = "User deactivated successfully." })
            : BadRequest(new { message = "User deactivation failed." });
    }

    // PUT: api/User/reactivate/{id} — admin lifts a deactivation.
    [HttpPut("reactivate/{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ReactivateUserAsync(string id)
    {
        var result = await _userService.ReactivateUserAsync(id);
        return result
            ? Ok(new { message = "User reactivated successfully." })
            : BadRequest(new { message = "User reactivation failed." });
    }

    // DELETE: api/User/{id}
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteUserAsync(string id)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id)
            return BadRequest(new { message = "You cannot delete your own account." });

        var result = await _userService.DeleteUserAsync(id);
        return result
            ? Ok(new { message = "User deleted successfully." })
            : NotFound(new { message = "User not found or deletion failed." });
    }

    // GET: api/User/{id}/role
    [HttpGet("{id}/role")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetUserRoleAsync(string id)
    {
        var role = await _userService.GetUserRole(id);   // ← GetUserRole, not ChangeUserRole
        return role is null
            ? NotFound(new { message = "User or role not found." })
            : Ok(new { userId = id, role });
    }

    // PUT: api/User/{id}/role
    [HttpPut("{id}/role")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ChangeUserRoleAsync(
        string id, [FromBody] ChangeUserRoleDTO dto)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id)
            return BadRequest(new { message = "You cannot change your own role." });

        var result = await _userService.ChangeUserRoleAsync(id, dto.Role);
        return result
            ? Ok(new { message = "User role changed successfully." })
            : BadRequest(new { message = "Role change failed." });
    }
}