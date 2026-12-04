namespace EventManagement.Domain.Common;

/// <summary>Raised when a business rule inside the domain is violated.</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
