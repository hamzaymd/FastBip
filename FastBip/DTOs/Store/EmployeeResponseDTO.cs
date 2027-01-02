namespace FastBip.DTOs.Store
{
    public class EmployeeResponseDTO
    {
        public string UserId { get; set; } = string.Empty;

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string? Email { get; set; }

        /// <summary>Sign-in name of the account (the employee's email address).</summary>
        public string? UserName { get; set; }

        public string Role { get; set; } = string.Empty;

        /// <summary>First order number of this employee's block.</summary>
        public int OrderRangeStart { get; set; }

        /// <summary>Last order number of this employee's block.</summary>
        public int OrderRangeEnd { get; set; }

        /// <summary>
        /// Password the owner must give the employee. Only present in the response that
        /// creates the account — it is never stored in clear text and never returned
        /// again by the list endpoint, so show it once and let the employee change it.
        /// </summary>
        public string? TemporaryPassword { get; set; }
    }
}
