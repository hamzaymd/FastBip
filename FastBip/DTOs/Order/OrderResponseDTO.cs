
namespace FastBip.DTOs.Order;

public class OrderResponseDTO
{
    public Guid Id { get; set; }

    public Guid StoreId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string CustomerUrl { get; set; } = string.Empty;

            public DateTime CreatedAt { get; set; }

        public DateTime ExpiresAt { get; set; }

        /// <summary>Account that took the order (shown in "just created").</summary>
        public string? TakenByUserId { get; set; }

        public string? TakenByName { get; set; }
}
