namespace FastBip.DTOs.Order;

/// <summary>One line of the bulk "mark ready" answer: success or the reason it failed.</summary>
public class MarkReadyResultDTO
{
    public Guid OrderId { get; set; }

    public bool Ok { get; set; }

    /// <summary>The updated order when Ok is true; null otherwise.</summary>
    public OrderListItemDTO? Order { get; set; }

    /// <summary>English reason when Ok is false; null otherwise.</summary>
    public string? Error { get; set; }
}
