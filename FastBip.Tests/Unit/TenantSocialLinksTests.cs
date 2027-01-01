using FastBip.DTOs.Tenant;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services;
using FastBip.Tests.Infrastructure;
using Xunit;

namespace FastBip.Tests.Unit;

public sealed class TenantSocialLinksTests : IDisposable
{
    private readonly SqliteTestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private async Task<Guid> SeedTenantAsync()
    {
        using var context = _db.CreateContext();
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = $"Tenant-{Guid.NewGuid():N}" };
        context.Tenants.Add(tenant);
        await context.SaveChangesAsync();
        return tenant.Id;
    }

    [Fact]
    public async Task SetSocialLinks_StoresLinksAndExposesThemInBranding()
    {
        var tenantId = await SeedTenantAsync();

        using (var context = _db.CreateContext())
        {
            var service = new TenantService(context);
            var updated = await service.SetSocialLinksAsync(tenantId, new TenantSocialLinksDTO
            {
                WebsiteUrl = " https://pampam.ma ",
                InstagramUrl = "https://www.instagram.com/pampammorocco/"
            });

            Assert.NotNull(updated);
            Assert.Equal("https://pampam.ma", updated!.WebsiteUrl);
            Assert.Equal("https://www.instagram.com/pampammorocco/", updated.InstagramUrl);

            var branding = await service.GetBrandingAsync(tenantId);
            Assert.Equal("https://pampam.ma", branding!.WebsiteUrl);
            Assert.Equal("https://www.instagram.com/pampammorocco/", branding.InstagramUrl);
        }

        // An empty value removes the link so its button disappears.
        using (var context = _db.CreateContext())
        {
            var service = new TenantService(context);
            await service.SetSocialLinksAsync(tenantId, new TenantSocialLinksDTO
            {
                WebsiteUrl = "https://pampam.ma",
                InstagramUrl = ""
            });

            var branding = await service.GetBrandingAsync(tenantId);
            Assert.Equal("https://pampam.ma", branding!.WebsiteUrl);
            Assert.Null(branding.InstagramUrl);
        }
    }

    [Theory]
    [InlineData("javascript:alert(1)", "https://example.com")]
    [InlineData("example.com", "https://example.com")]
    [InlineData("https://example.com", "ftp://example.com")]
    public async Task SetSocialLinks_RejectsNonHttpLinks(string websiteUrl, string instagramUrl)
    {
        var tenantId = await SeedTenantAsync();

        using var context = _db.CreateContext();
        var service = new TenantService(context);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SetSocialLinksAsync(tenantId, new TenantSocialLinksDTO
            {
                WebsiteUrl = websiteUrl,
                InstagramUrl = instagramUrl
            }));
    }
}
