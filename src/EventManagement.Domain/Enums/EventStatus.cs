namespace EventManagement.Domain.Enums;

/// <summary>Stored lifecycle state. "Completed" is derived (see Event.GetEffectiveStatus).</summary>
public enum EventStatus
{
    Draft = 0,
    Published = 1,
    Cancelled = 2,
    Completed = 3
}
