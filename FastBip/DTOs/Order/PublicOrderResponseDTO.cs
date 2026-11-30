
namespace FastBip.DTOs.Order;

public class PublicOrderResponseDTO
{
    public string StoreName { get; set; } = string.Empty;

    public string OrderNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }
}
