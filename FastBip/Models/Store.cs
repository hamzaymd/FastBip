namespace FastBip.Models
{
    public class Store
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public Guid TenantId { get; set; }

        public Tenant Tenant { get; set; } = null!;
        public ICollection<RestaurantEmployee> Employees { get; set; } = new List<RestaurantEmployee>();
    }
}
