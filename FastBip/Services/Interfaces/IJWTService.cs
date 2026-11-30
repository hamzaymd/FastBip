using FastBip.Models;

namespace FastBip.Services.Interfaces
{
    public interface IJWTService
    {
        Task<string> GenerateTokenAsync(AppUser user);
    }
}