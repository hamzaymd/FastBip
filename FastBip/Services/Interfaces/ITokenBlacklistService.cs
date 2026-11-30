namespace FastBip.Services.Interfaces
{
    public interface ITokenBlacklistService
    {
        void Blacklist(string jti, DateTime expiresUtc);
        bool IsBlacklisted(string jti);
    }
}