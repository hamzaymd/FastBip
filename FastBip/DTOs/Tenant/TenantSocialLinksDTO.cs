namespace FastBip.DTOs.Tenant;

/// <summary>
/// Owner links shown as buttons on the customer order pages.
/// An empty value removes the link and hides its button.
/// </summary>
public class TenantSocialLinksDTO
{
    public string? WebsiteUrl { get; set; }

    public string? InstagramUrl { get; set; }
}
