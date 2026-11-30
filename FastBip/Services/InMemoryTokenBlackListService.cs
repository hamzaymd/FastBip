using System.Collections.Concurrent;
using FastBip.Services.Interfaces;

namespace FastBip.Services
{
    public class InMemoryTokenBlacklistService : ITokenBlacklistService
    {
        private readonly ConcurrentDictionary<string, DateTime> _cache = new();

        public void Blacklist(string jti, DateTime expiresUtc)
            => _cache[jti] = expiresUtc;

        public bool IsBlacklisted(string jti)
        {
            if (_cache.TryGetValue(jti, out var exp))
            {
                if (exp > DateTime.UtcNow) return true;
                _cache.TryRemove(jti, out _);
            }
            return false;
        }
    }
}