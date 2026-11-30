using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Store
{
    /// <summary>
    /// Adds a member of staff to a store. There are two modes:
    /// <list type="bullet">
    /// <item>
    /// <c>CreateAccount = true</c> — the owner is onboarding a brand new employee, so
    /// the API creates the account with the <c>Employee</c> role inside the store's
    /// workspace and returns the credentials to hand over. This is the normal path.
    /// </item>
    /// <item>
    /// <c>CreateAccount = false</c> — link an account that already exists (for example
    /// one created by a platform administrator) to the store.
    /// </item>
    /// </list>
    /// <para>
    /// Employees must not use the public signup page: <c>POST /api/Auth/register</c>
    /// creates a business owner (<c>Client</c>) together with its own trial workspace,
    /// which is why a self-registered "employee" could never be staff. Only this
    /// endpoint can hand out an <c>Employee</c> account.
    /// </para>
    /// </summary>
    public class AddStoreEmployeeDTO
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = string.Empty;

        /// <summary>True when the API should create a new Employee account for this email.</summary>
        public bool CreateAccount { get; set; }

        /// <summary>Required when <see cref="CreateAccount"/> is true.</summary>
        [StringLength(100)]
        public string? FirstName { get; set; }

        /// <summary>Required when <see cref="CreateAccount"/> is true.</summary>
        [StringLength(100)]
        public string? LastName { get; set; }

        /// <summary>
        /// Temporary password the owner hands to the employee. Optional: when it is
        /// omitted (or blank) the API generates a strong one and returns it once in
        /// <see cref="EmployeeResponseDTO.TemporaryPassword"/>. A supplied password must
        /// still satisfy the Identity policy (12+ characters, a digit, a symbol).
        /// Deliberately not annotated with a minimum length, so "blank" keeps meaning
        /// "generate one" instead of failing model validation.
        /// </summary>
        [StringLength(100)]
        public string? Password { get; set; }
    }
}
