namespace FastBip.Models;

/// <summary>Commercial tier of a workspace. Limits are derived from it.</summary>
public enum TenantPlan
{
    Trial = 0,
    Starter = 1,
    Pro = 2
}

/// <summary>
/// Billing state. A suspended workspace keeps its data but cannot create stores,
/// staff or orders; nothing is deleted when a subscription lapses.
/// </summary>
public enum SubscriptionStatus
{
    Trialing = 0,
    Active = 1,
    PastDue = 2,
    Suspended = 3
}

/// <summary>
/// What each plan may create. Kept in one place so the server stays the only
/// source of truth: the UI renders these numbers, it never decides them.
/// </summary>
public static class TenantLimits
{
    public static (int Stores, int Employees) For(TenantPlan plan) => plan switch
    {
        TenantPlan.Trial => (1, 3),
        TenantPlan.Starter => (3, 10),
        TenantPlan.Pro => (10, 50),
        _ => (1, 1)
    };

    /// <summary>True when the workspace may still create new records.</summary>
    public static bool IsWritable(SubscriptionStatus status) =>
        status != SubscriptionStatus.Suspended;
}

public class Tenant
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Defaults suit an admin-created, already-paying workspace.</summary>
    public TenantPlan Plan { get; set; } = TenantPlan.Starter;

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;

    /// <summary>Null once the workspace is no longer trialing.</summary>
    public DateTime? TrialEndsAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Square PNG logo shown on the Home Screen icon and on alerts.</summary>
    public byte[]? Logo { get; set; }

    public DateTime? LogoUpdatedAt { get; set; }

    /// <summary>Owner website shown on the customer order pages; null hides it.</summary>
    public string? WebsiteUrl { get; set; }

    /// <summary>Instagram profile shown on the customer order pages; null hides it.</summary>
    public string? InstagramUrl { get; set; }

    public ICollection<AppUser> Users { get; set; }
        = new List<AppUser>();

    public ICollection<Store> Stores { get; set; }   // ← removed '?'
        = new List<Store>();
}
