namespace EventManagement.Domain.Entities;

public class Notification
{
    private Notification() { } // EF Core

    public Notification(Guid userId, string title, string message)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Title = title;
        Message = message;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public bool IsRead { get; private set; }

    public void MarkRead() => IsRead = true;
}
