using System.IdentityModel.Tokens.Jwt;
using EventManagement.Application.Exceptions;
using EventManagement.Application.Services;
using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Identity;
using EventManagement.Infrastructure.Persistence;
using EventManagement.Infrastructure.Persistence.Repositories;
using EventManagement.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EventManagement.Tests.Infrastructure;

public class PersistenceTests
{
    private static Event NewEvent(Guid organiserId, int capacity = 1) => new("Azure Day", "desc", EventCategory.Training, "Pune",
        DateTime.UtcNow.AddDays(3), DateTime.UtcNow.AddDays(3).AddHours(4), capacity, organiserId);

    [Fact]
    public async Task Two_requests_changing_the_same_event_cannot_both_succeed()
    {
        using var fx = new SqliteFixture();
        Guid eventId;
        using (var seed = fx.NewContext())
        {
            var ev = NewEvent(Guid.NewGuid());
            seed.Events.Add(ev);
            await seed.SaveChangesAsync();
            eventId = ev.Id;
        }

        using var dbA = fx.NewContext();
        using var dbB = fx.NewContext();
        var evA = await dbA.Events.SingleAsync(e => e.Id == eventId);
        var evB = await dbB.Events.SingleAsync(e => e.Id == eventId);

        evA.Touch();
        await new UnitOfWork(dbA).SaveChangesAsync();          // first booking wins

        evB.Touch();
        await Assert.ThrowsAsync<ConcurrencyException>(() => new UnitOfWork(dbB).SaveChangesAsync());   // second must retry
    }

    [Fact]
    public async Task Unique_index_rejects_a_duplicate_booking_for_the_same_user_and_event()
    {
        using var fx = new SqliteFixture();
        using var db = fx.NewContext();
        var ev = NewEvent(Guid.NewGuid(), 5);
        db.Events.Add(ev);
        var user = Guid.NewGuid();
        db.Bookings.Add(new Booking(ev.Id, user, BookingStatus.Confirmed));
        db.Bookings.Add(new Booking(ev.Id, user, BookingStatus.Confirmed));

        await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(db).SaveChangesAsync());
    }

    [Fact]
    public async Task Dates_come_back_from_the_database_as_utc()
    {
        using var fx = new SqliteFixture();
        Guid id;
        using (var db = fx.NewContext())
        {
            var ev = NewEvent(Guid.NewGuid());
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            id = ev.Id;
        }
        using var read = fx.NewContext();
        var loaded = await read.Events.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.Equal(DateTimeKind.Utc, loaded.StartsAtUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, loaded.CreatedAtUtc.Kind);
    }

    /// <summary>Real EF repositories + real services: capacity, waitlist and promotion end to end.</summary>
    [Fact]
    public async Task Booking_flow_with_real_repositories_respects_capacity_and_promotes_the_waitlist()
    {
        using var fx = new SqliteFixture();
        var organiser = Guid.NewGuid();
        var currentUser = new FakeCurrentUser { UserId = organiser, Role = Roles.Organiser };

        BookingService Bookings(EventManagement.Infrastructure.Persistence.AppDbContext db)
        {
            var events = new EfEventRepository(db);
            var bookings = new EfBookingRepository(db);
            var notes = new EfNotificationRepository(db);
            return new BookingService(events, bookings, notes, new UnitOfWork(db), currentUser, new SeatAllocator(bookings, notes));
        }

        Guid eventId;
        using (var db = fx.NewContext())
        {
            var ev = NewEvent(organiser, capacity: 1);
            ev.Publish();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            eventId = ev.Id;
        }

        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        currentUser.UserId = first; currentUser.Role = Roles.Participant;
        using var db1 = fx.NewContext();
        var b1 = await Bookings(db1).BookAsync(eventId);

        currentUser.UserId = second;
        using var db2 = fx.NewContext();
        var b2 = await Bookings(db2).BookAsync(eventId);

        Assert.Equal("Confirmed", b1.Status);
        Assert.Equal("Waitlisted", b2.Status);
        Assert.Equal(1, b2.WaitlistPosition);

        // The first person cancels -> the second is promoted automatically.
        currentUser.UserId = first;
        using var db3 = fx.NewContext();
        await Bookings(db3).CancelAsync(b1.Id);

        using var check = fx.NewContext();
        var promoted = await check.Bookings.AsNoTracking().SingleAsync(b => b.UserId == second);
        Assert.Equal(BookingStatus.Confirmed, promoted.Status);
        Assert.Equal(1, await new EfBookingRepository(check).CountConfirmedAsync(eventId));
    }

    [Fact]
    public async Task Participant_list_joins_booking_with_user_details()
    {
        using var fx = new SqliteFixture();
        using var db = fx.NewContext();
        var userId = Guid.NewGuid();
        db.Users.Add(new ApplicationUser { Id = userId, UserName = "pat@test.com", Email = "pat@test.com", FullName = "Pat Participant" });
        var ev = NewEvent(Guid.NewGuid(), 5);
        db.Events.Add(ev);
        db.Bookings.Add(new Booking(ev.Id, userId, BookingStatus.Confirmed));
        await db.SaveChangesAsync();

        var list = await new EfBookingRepository(db).GetParticipantsAsync(ev.Id);

        Assert.Single(list);
        Assert.Equal("Pat Participant", list[0].FullName);
        Assert.Equal("Confirmed", list[0].Status);
    }
}

public class JwtTokenServiceTests
{
    [Fact]
    public void Token_contains_subject_role_and_expiry()
    {
        var options = Options.Create(new JwtOptions { Key = new string('k', 40), ExpiryMinutes = 30 });
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = "olivia@test.com", FullName = "Olivia" };

        var (token, expires) = new JwtTokenService(options).Create(user, Roles.Organiser);
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal(user.Id.ToString(), parsed.Subject);
        Assert.Equal(Roles.Organiser, parsed.Claims.Single(c => c.Type == "role").Value);
        Assert.True(expires > DateTime.UtcNow.AddMinutes(29));
        Assert.True(parsed.ValidTo <= expires.AddSeconds(1));
    }
}
