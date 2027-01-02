namespace FastBip.Models
{
    public class RestaurantEmployee
    {
        public string UserId { get; set; } = string.Empty;
        public AppUser User { get; set; } = null!;

        public Guid RestaurantId { get; set; }
        public Store Store { get; set; } = null!;

        /// <summary>First order number of this employee's block (21, 51, 81, ...).</summary>
        public int OrderRangeStart { get; set; }
    }
}
