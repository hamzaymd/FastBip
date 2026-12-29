using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Order;

public class CreateOrderDTO
{
    public Guid StoreId { get; set; }

    [StringLength(10)]
    public string OrderNumber { get; set; } = string.Empty;
}
