using EventManagement.Application.Abstractions;
using EventManagement.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _db;
    public UnitOfWork(AppDbContext db) => _db = db;

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyException("The event was changed by someone else. Please try again.", ex);
        }
        catch (DbUpdateException ex)
        {
            // e.g. the unique (event, user) index when the same person double-clicks "Book".
            throw new ConflictException("That request conflicts with existing data.", ex);
        }
    }

    public void DiscardChanges() => _db.ChangeTracker.Clear();
}
