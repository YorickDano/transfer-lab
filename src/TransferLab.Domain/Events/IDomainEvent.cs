using TransferLab.Domain.ValueObjects;

namespace TransferLab.Domain.Events;

public interface IDomainEvent
{
    TransferId TransferId { get; }
    string CorrelationId { get; }
    DateTimeOffset OccurredAtUtc { get; }
}
