namespace FastBip.DTOs.Store
{
    public class StoreResponseDTO
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid TenantId { get; set; }
    }
}