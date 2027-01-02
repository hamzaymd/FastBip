using FastBip.DTOs.Order;
using FastBip.Models;

namespace FastBip.Services.Interfaces
{
    public interface IOrderService
    {
        Task<OrderResponseDTO> CreateOrderAsync(
            CreateOrderDTO dto,
            string userId,
            bool isAdmin);

        Task<PublicOrderResponseDTO?> GetOrderByTokenAsync(
            string token);

        /// <summary>Order id behind a QR token, or null when unknown or expired.</summary>
        Task<Guid?> GetActiveOrderIdAsync(string token);

        /// <summary>
        /// Live order of this number at the store, found from the permanent store
        /// QR code. Null when the number is not live (unknown, collected, cancelled).
        /// </summary>
        Task<PublicOrderResponseDTO?> GetLatestOrderAsync(
            Guid storeId,
            string orderNumber,
            string? orderKey = null);

        /// <summary>Numbers with a live order at the store, for the permanent QR board.</summary>
        Task<List<PublicStoreOrderDTO>> GetPublicStoreOrdersAsync(Guid storeId);

        /// <summary>
        /// Customer typed this number on the public page. Returns false when no live
        /// order has that number or the key does not match it.
        /// </summary>
        Task<bool> AcknowledgeOrderNumberAsync(Guid storeId, string orderNumber, string? orderKey);

        /// <summary>
        /// Order id behind a store order number and its order key, for push
        /// subscriptions sent from the permanent store QR page. Null when no live
        /// order has that number or the key does not match it.
        /// </summary>
        Task<Guid?> GetActiveOrderIdByNumberAsync(Guid storeId, string orderNumber, string? orderKey);

        /// <summary>Customer opened the tracking page: stop repeating its pending alerts.</summary>
        Task AcknowledgeOrderPushAsync(Guid orderId);

        /// <summary>
        /// Order number blocks the caller may use at this store, with the
        /// numbers in those blocks that no active order uses.
        /// </summary>
        Task<OrderNumberAvailabilityDTO> GetAvailableNumbersAsync(
            Guid storeId,
            string userId,
            bool isAdmin);

        Task<List<OrderListItemDTO>> GetOrdersAsync(
            Guid storeId,
            string userId,
            bool isAdmin);

        /// <summary>Null when the order does not exist or is outside the caller's access.</summary>
        Task<OrderListItemDTO?> ChangeStatusAsync(
            Guid orderId,
            OrderStatus target,
            string userId,
            bool isAdmin);

        /// <summary>
        /// Marks several orders Ready in one call. Each order is handled on its
        /// own: a bad or already-ready order is reported in its line and never
        /// stops the others. Every order that becomes Ready still queues its own
        /// alerts.
        /// </summary>
        Task<List<MarkReadyResultDTO>> MarkReadyBulkAsync(
            List<Guid> orderIds,
            string userId,
            bool isAdmin);

        /// <summary>
        /// Sends one extra "ready" reminder to the customer devices subscribed to
        /// a ready order. Null when the order does not exist or is outside the
        /// caller's access.
        /// </summary>
        Task<OrderReminderResultDTO?> SendReminderAsync(
            Guid orderId,
            string userId,
            bool isAdmin);
    }
}
