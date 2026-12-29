using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Auth
{
    public class RegisterDTO
    {
        [Required]
        [StringLength(100, MinimumLength = 1)]
        public string FirstName { get; set; } = string.Empty;
        [Required]
        [StringLength(100, MinimumLength = 1)]
        public string LastName { get; set; } = string.Empty;

        /// <summary>
        /// Name of the workspace created with the account. Optional: when it is
        /// omitted the workspace is named after the owner.
        /// </summary>
        [StringLength(200, MinimumLength = 1)]
        public string? BusinessName { get; set; }
        [Required]
        [EmailAddress(ErrorMessage = "Invalid email format.")]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;
        [Required]
        [StringLength(100, MinimumLength = 3)]
        public string Username { get; set; } = string.Empty;
        [Required]
        [StringLength(100, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 8)]
        public string Password { get; set; } = string.Empty;
    }
}
