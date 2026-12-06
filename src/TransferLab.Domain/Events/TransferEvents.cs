using TransferLab.Domain.ValueObjects;

namespace TransferLab.Domain.Events;

public sealed record TransferCreated(
    TransferId TransferId,
    string SenderId,
    string RecipientId,
    Money Amount,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record PayinRequested(
    TransferId TransferId,
    string SenderId,
    Money Amount,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record TransferSubmitted(
    TransferId TransferId,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record PayoutRequested(
    TransferId TransferId,
    string RecipientId,
    Money Amount,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record TransferPaid(
    TransferId TransferId,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record TransferRejected(
    TransferId TransferId,
    string Reason,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record TransferCancelled(
    TransferId TransferId,
    string Reason,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record PayinFailed(
    TransferId TransferId,
    string Reason,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record RefundRequested(
    TransferId TransferId,
    string SenderId,
    Money Amount,
    string Reason,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record TransferRefunded(
    TransferId TransferId,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record PayoutFailed(
    TransferId TransferId,
    string Reason,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record TransferEscalatedToManualReview(
    TransferId TransferId,
    string Reason,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;
