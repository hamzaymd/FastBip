
using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Auth;

public class LoginDTO : IValidatableObject
{
    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(100, MinimumLength = 3)]
    public string? Username { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 1)]
    public string Password { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(
        ValidationContext context)
    {
        var hasEmail = !string.IsNullOrWhiteSpace(Email);
        var hasUsername = !string.IsNullOrWhiteSpace(Username);

        if (!hasEmail && !hasUsername)
        {
            yield return new ValidationResult(
                "Email or username is required.",
                [nameof(Email), nameof(Username)]);
        }

        if (hasEmail && hasUsername)
        {
            yield return new ValidationResult(
                "Provide only one identifier.",
                [nameof(Email), nameof(Username)]);
        }

        if (hasEmail &&
            !new EmailAddressAttribute().IsValid(Email))
        {
            yield return new ValidationResult(
                "Invalid email format.",
                [nameof(Email)]);
        }
    }
}
