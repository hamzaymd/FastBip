namespace FastBip.DTOs.Order;

/// <summary>Order ids selected on the board for a single "mark ready" action.</summary>
public class MarkReadyBulkDTO
{
    public List<Guid> OrderIds { get; set; } = [];
}
