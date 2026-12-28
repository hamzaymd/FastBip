
namespace FastBip.DTOs.Order;

public class PublicOrderResponseDTO
{
    public string StoreName { get; set; } = string.Empty;

    public string OrderNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Set only on the permanent-QR lookup. The page sends it back when it
    /// acknowledges the Ready status; it is not the full customer token.
    /// </summary>
    public string? OrderKey { get; set; }
}
