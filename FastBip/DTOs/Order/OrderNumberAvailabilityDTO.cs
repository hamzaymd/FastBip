namespace FastBip.DTOs.Order;

/// <summary>One inclusive block of order numbers.</summary>
public class OrderNumberRangeDTO
{
    public int Start { get; set; }
    public int End { get; set; }
}

/// <summary>
/// Numbers the signed-in user may take at a store: the free numbers and the
/// blocks they belong to. The UI draws the keypad from the blocks.
/// </summary>
public class OrderNumberAvailabilityDTO
{
    public List<OrderNumberRangeDTO> Ranges { get; set; } = new();
    public List<int> Available { get; set; } = new();
}
