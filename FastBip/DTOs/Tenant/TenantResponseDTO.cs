namespace FastBip.DTOs.Tenant
{
    public class TenantResponseDTO
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;

        public int UserCount { get; set; }
        public int StoreCount { get; set; }

        /// <summary>"Trial", "Starter" or "Pro" — the enum name, ready for display.</summary>
        public string Plan { get; set; } = string.Empty;

        /// <summary>"Trialing", "Active", "PastDue" or "Suspended".</summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>Null when the workspace is not on a trial.</summary>
        public DateTime? TrialEndsAt { get; set; }

        /// <summary>Server-side limits for the plan; the client only renders them.</summary>
        public int StoreLimit { get; set; }

        public int EmployeeLimit { get; set; }

        /// <summary>Public URL of the workspace logo; null when none is uploaded.</summary>
        public string? LogoUrl { get; set; }

        /// <summary>Owner website link; null when none is set.</summary>
        public string? WebsiteUrl { get; set; }

        /// <summary>Owner Instagram link; null when none is set.</summary>
        public string? InstagramUrl { get; set; }
    }
}