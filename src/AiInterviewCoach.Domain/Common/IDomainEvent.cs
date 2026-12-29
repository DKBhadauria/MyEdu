namespace AiInterviewCoach.Domain.Common;

/// <summary>
/// Marker interface for domain events.
/// Domain events represent things that happened in the domain.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTime OccurredAt { get; }
}
