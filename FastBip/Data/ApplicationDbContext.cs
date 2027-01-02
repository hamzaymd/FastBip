using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using FastBip.Models;
using FastBip.Services.Interfaces;

namespace FastBip.Data
{
    public class ApplicationDbContext : IdentityDbContext<AppUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<Store> Stores => Set<Store>();
        public DbSet<RestaurantEmployee> RestaurantEmployees => Set<RestaurantEmployee>();
        public DbSet<Order> Orders { get; set; }
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
        public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
        public DbSet<PushOutboxItem> PushOutbox => Set<PushOutboxItem>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // ── RestaurantEmployee (composite PK) ──────────────────────
            builder.Entity<RestaurantEmployee>(e =>
            {
                e.HasKey(re => new { re.UserId, re.RestaurantId });

                // Two employees in one store can never share the same number block.
                e.HasIndex(re => new { re.RestaurantId, re.OrderRangeStart }).IsUnique();

                e.HasOne(re => re.User)
                 .WithMany(u => u.Employees)
                 .HasForeignKey(re => re.UserId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(re => re.Store)
                 .WithMany(r => r.Employees)
                 .HasForeignKey(re => re.RestaurantId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // ── Tenant ─────────────────────────────────────────────────
            builder.Entity<Tenant>(t =>
            {
                t.HasKey(x => x.Id);
                t.Property(x => x.Name).IsRequired().HasMaxLength(200);
                t.Property(x => x.WebsiteUrl).HasMaxLength(300);
                t.Property(x => x.InstagramUrl).HasMaxLength(300);
                t.HasIndex(x => x.Name).IsUnique();

                t.HasMany(x => x.Users)
                 .WithOne(u => u.Tenant)
                 .HasForeignKey(u => u.TenantId)
                 .OnDelete(DeleteBehavior.Restrict);

                t.HasMany(x => x.Stores)
                 .WithOne(s => s.Tenant)
                 .HasForeignKey(s => s.TenantId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // ── RefreshToken ───────────────────────────────────────────
            builder.Entity<RefreshToken>(token =>
            {
                token.HasKey(x => x.Id);
                token.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
                token.HasIndex(x => x.TokenHash).IsUnique();

                token.HasOne(x => x.User)
                     .WithMany()
                     .HasForeignKey(x => x.UserId)
                     .OnDelete(DeleteBehavior.Cascade);
            });

            // ── PushSubscription ──────────────────────────────────────
            builder.Entity<PushSubscription>(subscription =>
            {
                subscription.HasKey(x => x.Id);
                subscription.Property(x => x.Endpoint).IsRequired().HasMaxLength(450);
                subscription.Property(x => x.P256dh).IsRequired().HasMaxLength(200);
                subscription.Property(x => x.Auth).IsRequired().HasMaxLength(100);
                subscription.Property(x => x.Language)
                    .IsRequired()
                    .HasMaxLength(8)
                    .HasDefaultValue(PushLanguages.English);
                subscription.Property(x => x.DeviceName)
                    .IsRequired()
                    .HasMaxLength(80);
                subscription.HasIndex(x => x.Endpoint).IsUnique();
                subscription.HasIndex(x => x.UserId);
                subscription.HasIndex(x => x.OrderId);

                subscription.HasOne(x => x.User)
                            .WithMany()
                            .HasForeignKey(x => x.UserId)
                            .OnDelete(DeleteBehavior.Cascade);

                // A customer device follows one order and goes away with it.
                subscription.HasOne(x => x.Order)
                            .WithMany()
                            .HasForeignKey(x => x.OrderId)
                            .OnDelete(DeleteBehavior.Cascade);
            });

            // ── PushOutboxItem ────────────────────────────────────────
            builder.Entity<PushOutboxItem>(item =>
            {
                item.HasKey(x => x.Id);
                item.Property(x => x.Title).IsRequired().HasMaxLength(200);
                item.Property(x => x.Body).IsRequired().HasMaxLength(500);
                item.Property(x => x.Translations).HasMaxLength(4000);
                item.Property(x => x.Url).IsRequired().HasMaxLength(300);
                item.Property(x => x.Tag).IsRequired().HasMaxLength(100);
                item.Property(x => x.LastError).HasMaxLength(500);
                item.HasIndex(x => new { x.CompletedAt, x.NextAttemptAt });
                item.HasIndex(x => x.StoreId);
                item.HasIndex(x => x.OrderId);
            });

            // ── Order ──────────────────────────────────────────────────
            builder.Entity<Order>(order =>
            {
                order.Property(x => x.CustomerToken).HasMaxLength(64);
                order.Property(x => x.CustomerTokenHash).HasMaxLength(64);
                order.HasIndex(x => x.CustomerTokenHash);

                // One live order per number at a store. Two staff can tap the
                // same number at once; the database decides the winner so both
                // rows can never be stored. Completed and cancelled numbers are
                // free again, so the index only covers the active states
                // (Pending = 0, Ready = 1, Preparing = 3).
                order.HasIndex(x => new { x.StoreId, x.OrderNumber })
                    .IsUnique()
                    .HasFilter("\"Status\" IN (0, 1, 3)");
            });

            // ── Store ──────────────────────────────────────────────────
            builder.Entity<Store>(s =>
            {
                s.HasKey(x => x.Id);
                s.Property(x => x.Name).IsRequired().HasMaxLength(200);

                // Composite unique: list-by-tenant is fast + prevents duplicate names per tenant
                s.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            });



        }
    }
}