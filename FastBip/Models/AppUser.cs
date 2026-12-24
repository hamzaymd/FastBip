using Microsoft.AspNetCore.Identity;
using System.ComponentModel.Design;

namespace FastBip.Models;

public class AppUser : IdentityUser
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    public Guid? TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Kept for account state; sign-in no longer writes it.</summary>
    public bool IsActive { get; set; }

    /// <summary>Banned account: cannot sign in and cannot refresh a session.</summary>
    public bool IsDeactivated { get; set; }

    /// <summary>
    /// Bumped on password reset. Access tokens carry the version they were
    /// issued with and are rejected once the stored value no longer matches.
    /// </summary>
    public int AccessTokenVersion { get; set; }
    public ICollection<RestaurantEmployee> Employees { get; set; } = new List<RestaurantEmployee>();
}