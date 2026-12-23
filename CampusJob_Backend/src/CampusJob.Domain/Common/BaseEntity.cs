namespace CampusJob.Domain.Common;

public interface IDomainEvent
{
    DateTime OccurredOnUtc { get; }
}

/// <summary>Identity and transient domain events; timestamps belong to individual tables.</summary>
public abstract class BaseEntity<TId>
{
    public TId Id { get; set; } = default!;
    private readonly List<IDomainEvent> _domainEvents = new();
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();
    public void AddDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void RemoveDomainEvent(IDomainEvent domainEvent) => _domainEvents.Remove(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();
}
