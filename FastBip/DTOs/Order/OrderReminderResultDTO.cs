namespace FastBip.DTOs.Order;

/// <summary>Result of a manual reminder sent to a ready order's customer devices.</summary>
public class OrderReminderResultDTO
{
    /// <summary>Customer devices subscribed to the order at the time of the request.</summary>
    public int Devices { get; set; }
}
