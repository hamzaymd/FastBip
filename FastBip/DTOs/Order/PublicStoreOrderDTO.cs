namespace FastBip.DTOs.Order;

/// <summary>
/// One row of the customer-facing board of a store. The permanent QR code shows
/// this list; the customer taps their number. No token, no account.
/// </summary>
public class PublicStoreOrderDTO
{
    /// <summary>Unique internal id of this order, independent of the number.</summary>
    public Guid OrderId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
}
