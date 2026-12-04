using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EventManagement.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Event> Events => Set<Event>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Notification> Notifications => Set<Notification>();

    // SQL Server / SQLite return DateTime with Kind=Unspecified. Force UTC so the JSON always ends in "Z".
    private static readonly ValueConverter<DateTime, DateTime> Utc =
        new(v => DateTime.SpecifyKind(v, DateTimeKind.Utc), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private static readonly ValueConverter<DateTime?, DateTime?> UtcNullable =
        new(v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.CreatedAtUtc).HasConversion(Utc);
        });

        builder.Entity<Event>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.Location).HasMaxLength(200).IsRequired();
            e.Property(x => x.StartsAtUtc).HasConversion(Utc);
            e.Property(x => x.EndsAtUtc).HasConversion(Utc);
            e.Property(x => x.CreatedAtUtc).HasConversion(Utc);
            // Optimistic concurrency: every booking change bumps Version, so two simultaneous
            // requests for the last seat can't both succeed.
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasIndex(x => new { x.Status, x.StartsAtUtc });
            e.HasIndex(x => x.OrganiserId);
            e.HasMany(x => x.Bookings).WithOne(b => b.Event).HasForeignKey(b => b.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Booking>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.CreatedAtUtc).HasConversion(Utc);
            e.Property(x => x.CancelledAtUtc).HasConversion(UtcNullable);
            // One row per user per event: stops duplicate registrations even under concurrent requests.
            e.HasIndex(x => new { x.EventId, x.UserId }).IsUnique();
            e.HasIndex(x => x.UserId);
        });

        builder.Entity<Notification>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Message).HasMaxLength(1000).IsRequired();
            e.Property(x => x.CreatedAtUtc).HasConversion(Utc);
            e.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        });
    }
}
