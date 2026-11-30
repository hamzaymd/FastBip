
namespace FastBip.DTOs.Order;

public class CreateOrderDTO
{
    public Guid StoreId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;
}
