namespace FastBip.DTOs.Order
{
    public class OrderListItemDTO
    {
        public Guid Id { get; set; }

        public Guid StoreId { get; set; }

        public string StoreName { get; set; } = string.Empty;

        public string OrderNumber { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        /// <summary>Customer tracking URL; empty for orders created before
        /// the raw token was stored.</summary>
        public string CustomerUrl { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public DateTime? ReadyAt { get; set; }

        /// <summary>Account that took the order, so the board shows who is responsible.</summary>
        public string? TakenByUserId { get; set; }

        public string? TakenByName { get; set; }
    }
}
