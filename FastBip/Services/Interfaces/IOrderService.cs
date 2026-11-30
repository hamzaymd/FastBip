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

        /// <summary>Customer opened the tracking page: stop repeating its pending alerts.</summary>
        Task AcknowledgeOrderPushAsync(Guid orderId);

        /// <summary>Numbers 1–30 not used by an active order in this store.</summary>
        Task<List<int>> GetAvailableNumbersAsync(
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
    }
}
