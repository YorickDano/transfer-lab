using System.Collections.Frozen;
using TransferLab.Domain.Events;
using TransferLab.Domain.Exceptions;
using TransferLab.Domain.ValueObjects;

namespace TransferLab.Domain.Transfers;

public sealed class Transfer
{
    private enum TransferTrigger
    {
        StartPayin,
        Reject,
        Cancel,
        MarkSubmitted,
        FailPayin,
        DispatchPayout,
        MarkPaid,
        FailPayout,
        EscalateToManualReview,
        StartRefund,
        MarkRefunded
    }

    private static readonly FrozenDictionary<(TransferStatus Current, TransferTrigger Trigger), TransferStatus>
        TransitionTable = new Dictionary<(TransferStatus, TransferTrigger), TransferStatus>
        {
            [(TransferStatus.Created, TransferTrigger.StartPayin)] = TransferStatus.PayinPending,
            [(TransferStatus.Created, TransferTrigger.Reject)] = TransferStatus.Rejected,
            [(TransferStatus.Created, TransferTrigger.Cancel)] = TransferStatus.Cancelled,
            [(TransferStatus.PayinPending, TransferTrigger.MarkSubmitted)] = TransferStatus.Submitted,
            [(TransferStatus.PayinPending, TransferTrigger.FailPayin)] = TransferStatus.PayinFailed,
            [(TransferStatus.Submitted, TransferTrigger.DispatchPayout)] = TransferStatus.PayoutPending,
            [(TransferStatus.Submitted, TransferTrigger.Cancel)] = TransferStatus.Refunding,
            [(TransferStatus.PayoutPending, TransferTrigger.MarkPaid)] = TransferStatus.Paid,
            [(TransferStatus.PayoutPending, TransferTrigger.FailPayout)] = TransferStatus.PayoutFailed,
            [(TransferStatus.PayoutPending, TransferTrigger.EscalateToManualReview)] = TransferStatus.ManualReview,
            [(TransferStatus.PayoutFailed, TransferTrigger.StartRefund)] = TransferStatus.Refunding,
            [(TransferStatus.Refunding, TransferTrigger.MarkRefunded)] = TransferStatus.Refunded,
            [(TransferStatus.Refunding, TransferTrigger.EscalateToManualReview)] = TransferStatus.ManualReview,
            [(TransferStatus.ManualReview, TransferTrigger.MarkPaid)] = TransferStatus.Paid,
            [(TransferStatus.ManualReview, TransferTrigger.StartRefund)] = TransferStatus.Refunding,
            [(TransferStatus.ManualReview, TransferTrigger.DispatchPayout)] = TransferStatus.PayoutPending
        }.ToFrozenDictionary();

    private readonly List<IDomainEvent> _domainEvents = [];

    public TransferId Id { get; }
    public string SenderId { get; }
    public string RecipientId { get; }
    public Money Amount { get; }
    public string CorrelationId { get; }
    public TransferStatus Status { get; private set; }
    public long Version { get; private set; }
    public string? StatusReason { get; private set; }
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    private Transfer(
        TransferId id,
        string senderId,
        string recipientId,
        Money amount,
        string correlationId,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        SenderId = senderId;
        RecipientId = recipientId;
        Amount = amount;
        CorrelationId = correlationId;
        Status = TransferStatus.Created;
        Version = 0;

        _domainEvents.Add(new TransferCreated(id, senderId, recipientId, amount, correlationId, createdAtUtc));
    }

    public static Transfer Create(
        TransferId id,
        string senderId,
        string recipientId,
        Money amount,
        string correlationId,
        DateTimeOffset createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(amount);

        if (amount.Amount <= 0m)
        {
            throw new DomainException($"Transfer amount must be strictly positive, got {amount.Amount} {amount.Currency}.");
        }

        var normalizedSender = RequireNonBlank(senderId, nameof(senderId));
        var normalizedRecipient = RequireNonBlank(recipientId, nameof(recipientId));
        var normalizedCorrelation = RequireNonBlank(correlationId, nameof(correlationId));

        if (string.Equals(normalizedSender, normalizedRecipient, StringComparison.Ordinal))
        {
            throw new DomainException("Sender and recipient must be different.");
        }

        return new Transfer(id, normalizedSender, normalizedRecipient, amount, normalizedCorrelation, createdAtUtc);
    }

    public void StartPayin(DateTimeOffset occurredAtUtc)
    {
        TransitionBy(TransferTrigger.StartPayin, TransferStatus.PayinPending);
        _domainEvents.Add(new PayinRequested(Id, SenderId, Amount, CorrelationId, occurredAtUtc));
    }

    public void MarkSubmitted(DateTimeOffset occurredAtUtc)
    {
        TransitionBy(TransferTrigger.MarkSubmitted, TransferStatus.Submitted);
        _domainEvents.Add(new TransferSubmitted(Id, CorrelationId, occurredAtUtc));
    }

    public void DispatchPayout(DateTimeOffset occurredAtUtc)
    {
        TransitionBy(TransferTrigger.DispatchPayout, TransferStatus.PayoutPending);
        StatusReason = null;
        _domainEvents.Add(new PayoutRequested(Id, RecipientId, Amount, CorrelationId, occurredAtUtc));
    }

    public void MarkPaid(DateTimeOffset occurredAtUtc)
    {
        TransitionBy(TransferTrigger.MarkPaid, TransferStatus.Paid);
        StatusReason = null;
        _domainEvents.Add(new TransferPaid(Id, CorrelationId, occurredAtUtc));
    }

    public void Reject(string reason, DateTimeOffset occurredAtUtc)
    {
        var normalizedReason = RequireNonBlank(reason, nameof(reason));
        TransitionBy(TransferTrigger.Reject, TransferStatus.Rejected);
        StatusReason = normalizedReason;
        _domainEvents.Add(new TransferRejected(Id, normalizedReason, CorrelationId, occurredAtUtc));
    }

    public void Cancel(string reason, DateTimeOffset occurredAtUtc)
    {
        var normalizedReason = RequireNonBlank(reason, nameof(reason));
        var nextStatus = TransitionBy(TransferTrigger.Cancel, TransferStatus.Cancelled);
        StatusReason = normalizedReason;

        IDomainEvent domainEvent = nextStatus == TransferStatus.Cancelled
            ? new TransferCancelled(Id, normalizedReason, CorrelationId, occurredAtUtc)
            : new RefundRequested(Id, SenderId, Amount, normalizedReason, CorrelationId, occurredAtUtc);

        _domainEvents.Add(domainEvent);
    }

    public void FailPayin(string reason, DateTimeOffset occurredAtUtc)
    {
        var normalizedReason = RequireNonBlank(reason, nameof(reason));
        TransitionBy(TransferTrigger.FailPayin, TransferStatus.PayinFailed);
        StatusReason = normalizedReason;
        _domainEvents.Add(new PayinFailed(Id, normalizedReason, CorrelationId, occurredAtUtc));
    }

    public void MarkRefunded(DateTimeOffset occurredAtUtc)
    {
        TransitionBy(TransferTrigger.MarkRefunded, TransferStatus.Refunded);
        _domainEvents.Add(new TransferRefunded(Id, CorrelationId, occurredAtUtc));
    }

    public void FailPayout(string reason, DateTimeOffset occurredAtUtc)
    {
        var normalizedReason = RequireNonBlank(reason, nameof(reason));
        TransitionBy(TransferTrigger.FailPayout, TransferStatus.PayoutFailed);
        StatusReason = normalizedReason;
        _domainEvents.Add(new PayoutFailed(Id, normalizedReason, CorrelationId, occurredAtUtc));
    }

    public void StartRefund(string reason, DateTimeOffset occurredAtUtc)
    {
        var normalizedReason = RequireNonBlank(reason, nameof(reason));
        TransitionBy(TransferTrigger.StartRefund, TransferStatus.Refunding);
        StatusReason = normalizedReason;
        _domainEvents.Add(new RefundRequested(Id, SenderId, Amount, normalizedReason, CorrelationId, occurredAtUtc));
    }

    public void EscalateToManualReview(string reason, DateTimeOffset occurredAtUtc)
    {
        var normalizedReason = RequireNonBlank(reason, nameof(reason));
        TransitionBy(TransferTrigger.EscalateToManualReview, TransferStatus.ManualReview);
        StatusReason = normalizedReason;
        _domainEvents.Add(new TransferEscalatedToManualReview(Id, normalizedReason, CorrelationId, occurredAtUtc));
    }

    public IReadOnlyList<IDomainEvent> DequeueDomainEvents()
    {
        var copy = _domainEvents.ToArray();
        _domainEvents.Clear();
        return copy;
    }

    private TransferStatus TransitionBy(TransferTrigger trigger, TransferStatus fallbackAttemptedStatus)
    {
        if (!TransitionTable.TryGetValue((Status, trigger), out var nextStatus))
        {
            throw new InvalidTransferStateTransitionException(Id, Status, fallbackAttemptedStatus);
        }

        Status = nextStatus;
        Version++;
        return nextStatus;
    }

    private static string RequireNonBlank(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{name} is required.");
        }

        return value.Trim();
    }
}
