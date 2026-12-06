using TransferLab.Domain.Events;
using TransferLab.Domain.Exceptions;
using TransferLab.Domain.Transfers;
using TransferLab.Domain.ValueObjects;
using Xunit;

namespace TransferLab.Domain.Tests;

public class TransferTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Creating_transfer_starts_in_Created_status_and_records_TransferCreated_event()
    {
        var id = TransferId.New();
        var amount = Money.Of(250.00m, "USD");

        var transfer = Transfer.Create(id, "sender-1", "recipient-1", amount, "corr-1", T0);

        Assert.Equal(id, transfer.Id);
        Assert.Equal("sender-1", transfer.SenderId);
        Assert.Equal("recipient-1", transfer.RecipientId);
        Assert.Equal(amount, transfer.Amount);
        Assert.Equal("corr-1", transfer.CorrelationId);
        Assert.Equal(TransferStatus.Created, transfer.Status);
        Assert.Equal(0, transfer.Version);

        var ev = Assert.IsType<TransferCreated>(Assert.Single(transfer.DomainEvents));
        Assert.Equal(id, ev.TransferId);
        Assert.Equal("corr-1", ev.CorrelationId);
        Assert.Equal(T0, ev.OccurredAtUtc);
    }

    [Fact]
    public void TransferId_rejects_empty_guid()
    {
        Assert.Throws<DomainException>(() => TransferId.From(Guid.Empty));
    }

    [Fact]
    public void Creating_transfer_rejects_zero_amount()
    {
        Assert.Throws<DomainException>(() =>
            Transfer.Create(TransferId.New(), "sender-1", "recipient-1", Money.Of(0m, "USD"), "corr-1", T0));
    }

    [Fact]
    public void Creating_transfer_rejects_same_sender_and_recipient()
    {
        Assert.Throws<DomainException>(() =>
            Transfer.Create(TransferId.New(), "user-1", "user-1", Money.Of(10m, "USD"), "corr-1", T0));
    }

    [Theory]
    [InlineData("", "recipient-1", "corr-1")]
    [InlineData("   ", "recipient-1", "corr-1")]
    [InlineData("sender-1", "", "corr-1")]
    [InlineData("sender-1", "recipient-1", "")]
    public void Creating_transfer_rejects_blank_identifiers(string senderId, string recipientId, string correlationId)
    {
        Assert.Throws<DomainException>(() =>
            Transfer.Create(TransferId.New(), senderId, recipientId, Money.Of(10m, "USD"), correlationId, T0));
    }

    [Fact]
    public void Happy_path_moves_transfer_from_Created_to_Paid_and_emits_events()
    {
        var transfer = Transfer.Create(TransferId.New(), "sender-1", "recipient-1", Money.Of(100m, "USD"), "corr-1", T0);

        transfer.StartPayin(T0.AddSeconds(1));
        Assert.Equal(TransferStatus.PayinPending, transfer.Status);
        Assert.Equal(1, transfer.Version);

        transfer.MarkSubmitted(T0.AddSeconds(2));
        Assert.Equal(TransferStatus.Submitted, transfer.Status);
        Assert.Equal(2, transfer.Version);

        transfer.DispatchPayout(T0.AddSeconds(3));
        Assert.Equal(TransferStatus.PayoutPending, transfer.Status);
        Assert.Equal(3, transfer.Version);

        transfer.MarkPaid(T0.AddSeconds(4));
        Assert.Equal(TransferStatus.Paid, transfer.Status);
        Assert.Equal(4, transfer.Version);

        var events = transfer.DequeueDomainEvents();
        Assert.Collection(
            events,
            e => Assert.IsType<TransferCreated>(e),
            e => Assert.IsType<PayinRequested>(e),
            e => Assert.IsType<TransferSubmitted>(e),
            e => Assert.IsType<PayoutRequested>(e),
            e => Assert.IsType<TransferPaid>(e));
        Assert.Empty(transfer.DomainEvents);
    }

    [Fact]
    public void Transfer_can_be_rejected_before_payin_starts()
    {
        var transfer = CreateSampleTransfer();

        transfer.Reject("Limit exceeded", T0.AddSeconds(1));

        Assert.Equal(TransferStatus.Rejected, transfer.Status);
        Assert.Equal("Limit exceeded", transfer.StatusReason);
        Assert.Equal(1, transfer.Version);
        var ev = Assert.IsType<TransferRejected>(transfer.DomainEvents.Last());
        Assert.Equal("Limit exceeded", ev.Reason);
    }

    [Fact]
    public void Transfer_cancelled_before_payin_transitions_directly_to_Cancelled()
    {
        var transfer = CreateSampleTransfer();

        transfer.Cancel("Sender changed mind", T0.AddSeconds(1));

        Assert.Equal(TransferStatus.Cancelled, transfer.Status);
        Assert.Equal("Sender changed mind", transfer.StatusReason);
        var ev = Assert.IsType<TransferCancelled>(transfer.DomainEvents.Last());
        Assert.Equal("Sender changed mind", ev.Reason);
    }

    [Fact]
    public void Transfer_cancelled_after_payin_starts_Refunding_and_can_finish_Refunded()
    {
        var transfer = CreateSampleTransfer();
        transfer.StartPayin(T0.AddSeconds(1));
        transfer.MarkSubmitted(T0.AddSeconds(2));

        transfer.Cancel("Sender requested cancellation", T0.AddSeconds(3));

        Assert.Equal(TransferStatus.Refunding, transfer.Status);
        Assert.Equal("Sender requested cancellation", transfer.StatusReason);
        var refundRequested = Assert.IsType<RefundRequested>(transfer.DomainEvents.Last());
        Assert.Equal("Sender requested cancellation", refundRequested.Reason);

        transfer.MarkRefunded(T0.AddSeconds(4));

        Assert.Equal(TransferStatus.Refunded, transfer.Status);
        Assert.IsType<TransferRefunded>(transfer.DomainEvents.Last());
    }

    [Fact]
    public void Payin_failure_transitions_PayinPending_to_PayinFailed()
    {
        var transfer = CreateSampleTransfer();
        transfer.StartPayin(T0.AddSeconds(1));

        transfer.FailPayin("Insufficient funds", T0.AddSeconds(2));

        Assert.Equal(TransferStatus.PayinFailed, transfer.Status);
        Assert.Equal("Insufficient funds", transfer.StatusReason);
        var ev = Assert.IsType<PayinFailed>(transfer.DomainEvents.Last());
        Assert.Equal("Insufficient funds", ev.Reason);
    }

    [Fact]
    public void Transfer_cannot_be_cancelled_while_payin_is_in_flight()
    {
        var transfer = CreateSampleTransfer();
        transfer.StartPayin(T0.AddSeconds(1));
        var eventsBefore = transfer.DomainEvents.Count;

        var ex = Assert.Throws<InvalidTransferStateTransitionException>(
            () => transfer.Cancel("Too late", T0.AddSeconds(2)));

        Assert.Equal(TransferStatus.PayinPending, ex.CurrentStatus);
        Assert.Equal(nameof(Transfer.Cancel), ex.AttemptedAction);
        Assert.Equal(TransferStatus.PayinPending, transfer.Status);
        Assert.Equal(1, transfer.Version);
        Assert.Equal(eventsBefore, transfer.DomainEvents.Count);
    }

    [Fact]
    public void Failure_and_cancellation_methods_require_non_blank_reason()
    {
        var transfer = CreateSampleTransfer();

        Assert.Throws<DomainException>(() => transfer.Reject("   ", T0.AddSeconds(1)));
        Assert.Throws<DomainException>(() => transfer.Cancel("", T0.AddSeconds(1)));
        Assert.Equal(TransferStatus.Created, transfer.Status);
        Assert.Equal(0, transfer.Version);
    }

    [Fact]
    public void Payout_failure_transitions_through_Refunding_to_Refunded()
    {
        var transfer = ReachPayoutPending();

        transfer.FailPayout("Invalid recipient account", T0.AddSeconds(4));
        Assert.Equal(TransferStatus.PayoutFailed, transfer.Status);
        Assert.Equal("Invalid recipient account", transfer.StatusReason);
        Assert.IsType<PayoutFailed>(transfer.DomainEvents.Last());

        transfer.StartRefund("Automatic refund after payout failure", T0.AddSeconds(5));
        Assert.Equal(TransferStatus.Refunding, transfer.Status);
        Assert.IsType<RefundRequested>(transfer.DomainEvents.Last());

        transfer.MarkRefunded(T0.AddSeconds(6));
        Assert.Equal(TransferStatus.Refunded, transfer.Status);
        Assert.IsType<TransferRefunded>(transfer.DomainEvents.Last());
    }

    [Fact]
    public void Payout_timeout_escalates_to_ManualReview_and_can_be_resolved_as_Paid()
    {
        var transfer = ReachPayoutPending();

        transfer.EscalateToManualReview("Partner timed out", T0.AddMinutes(5));
        Assert.Equal(TransferStatus.ManualReview, transfer.Status);
        var escalated = Assert.IsType<TransferEscalatedToManualReview>(transfer.DomainEvents.Last());
        Assert.Equal("Partner timed out", escalated.Reason);

        transfer.MarkPaid(T0.AddMinutes(10));
        Assert.Equal(TransferStatus.Paid, transfer.Status);
        Assert.IsType<TransferPaid>(transfer.DomainEvents.Last());
    }

    [Fact]
    public void ManualReview_can_transition_to_Refunding_or_retry_PayoutPending()
    {
        var refundedCase = ReachPayoutPending();
        refundedCase.EscalateToManualReview("Partner timed out", T0.AddMinutes(5));
        refundedCase.StartRefund("Confirmed partner never paid", T0.AddMinutes(10));
        Assert.Equal(TransferStatus.Refunding, refundedCase.Status);
        var refundRequested = Assert.IsType<RefundRequested>(refundedCase.DomainEvents.Last());
        Assert.Equal("Confirmed partner never paid", refundRequested.Reason);
        Assert.Equal(refundedCase.Amount, refundRequested.Amount);

        var retryCase = ReachPayoutPending();
        retryCase.EscalateToManualReview("Partner maintenance window", T0.AddMinutes(5));
        retryCase.DispatchPayout(T0.AddMinutes(15));
        Assert.Equal(TransferStatus.PayoutPending, retryCase.Status);
        var payoutRequested = Assert.IsType<PayoutRequested>(retryCase.DomainEvents.Last());
        Assert.Equal(retryCase.RecipientId, payoutRequested.RecipientId);
        Assert.Equal(retryCase.Amount, payoutRequested.Amount);

        retryCase.MarkPaid(T0.AddMinutes(16));
        Assert.Equal(TransferStatus.Paid, retryCase.Status);
        Assert.IsType<TransferPaid>(retryCase.DomainEvents.Last());
    }

    [Fact]
    public void Refunding_failure_can_escalate_to_ManualReview()
    {
        var transfer = ReachPayoutPending();
        transfer.FailPayout("Partner rejected", T0.AddSeconds(4));
        transfer.StartRefund("Refund after payout failure", T0.AddSeconds(5));

        transfer.EscalateToManualReview("Wallet refund timed out", T0.AddMinutes(5));

        Assert.Equal(TransferStatus.ManualReview, transfer.Status);
        Assert.IsType<TransferEscalatedToManualReview>(transfer.DomainEvents.Last());
    }

    [Theory]
    [MemberData(nameof(DisallowedTransitions))]
    public void Disallowed_transition_throws_without_mutating_transfer(TransferStatus fromStatus, string actionName)
    {
        var transfer = CreateTransferInStatus(fromStatus);
        var versionBefore = transfer.Version;
        var eventsBefore = transfer.DomainEvents.Count;
        var reasonBefore = transfer.StatusReason;

        var ex = Assert.Throws<InvalidTransferStateTransitionException>(() =>
            TransitionActions[actionName](transfer));

        Assert.Equal(transfer.Id, ex.TransferId);
        Assert.Equal(fromStatus, ex.CurrentStatus);
        Assert.Equal(actionName, ex.AttemptedAction);
        Assert.Equal(fromStatus, transfer.Status);
        Assert.Equal(versionBefore, transfer.Version);
        Assert.Equal(eventsBefore, transfer.DomainEvents.Count);
        Assert.Equal(reasonBefore, transfer.StatusReason);
    }

    [Fact]
    public void Every_defined_TransferStatus_is_covered_by_transition_matrix()
    {
        foreach (var status in Enum.GetValues<TransferStatus>())
        {
            var transfer = CreateTransferInStatus(status);
            Assert.Equal(status, transfer.Status);
        }
    }

    public static IEnumerable<object[]> DisallowedTransitions()
    {
        // Independent spec of allowed actions per state (not read from Transfer internals).
        var allowedActions = new Dictionary<TransferStatus, HashSet<string>>
        {
            [TransferStatus.Created] = [nameof(Transfer.StartPayin), nameof(Transfer.Reject), nameof(Transfer.Cancel)],
            [TransferStatus.Rejected] = [],
            [TransferStatus.Cancelled] = [],
            [TransferStatus.PayinPending] = [nameof(Transfer.MarkSubmitted), nameof(Transfer.FailPayin)],
            [TransferStatus.PayinFailed] = [],
            [TransferStatus.Submitted] = [nameof(Transfer.DispatchPayout), nameof(Transfer.Cancel)],
            [TransferStatus.PayoutPending] = [nameof(Transfer.MarkPaid), nameof(Transfer.FailPayout), nameof(Transfer.EscalateToManualReview)],
            [TransferStatus.Paid] = [],
            [TransferStatus.PayoutFailed] = [nameof(Transfer.StartRefund)],
            [TransferStatus.Refunding] = [nameof(Transfer.MarkRefunded), nameof(Transfer.EscalateToManualReview)],
            [TransferStatus.Refunded] = [],
            [TransferStatus.ManualReview] = [nameof(Transfer.MarkPaid), nameof(Transfer.StartRefund), nameof(Transfer.DispatchPayout)]
        };

        foreach (var status in Enum.GetValues<TransferStatus>())
        {
            var allowed = allowedActions[status];
            foreach (var actionName in TransitionActions.Keys)
            {
                if (!allowed.Contains(actionName))
                {
                    yield return [status, actionName];
                }
            }
        }
    }

    private static readonly IReadOnlyDictionary<string, Action<Transfer>> TransitionActions =
        new Dictionary<string, Action<Transfer>>
        {
            [nameof(Transfer.StartPayin)] = t => t.StartPayin(T0.AddHours(1)),
            [nameof(Transfer.Reject)] = t => t.Reject("Rejected in test", T0.AddHours(1)),
            [nameof(Transfer.Cancel)] = t => t.Cancel("Cancelled in test", T0.AddHours(1)),
            [nameof(Transfer.MarkSubmitted)] = t => t.MarkSubmitted(T0.AddHours(1)),
            [nameof(Transfer.FailPayin)] = t => t.FailPayin("Payin failed in test", T0.AddHours(1)),
            [nameof(Transfer.DispatchPayout)] = t => t.DispatchPayout(T0.AddHours(1)),
            [nameof(Transfer.MarkPaid)] = t => t.MarkPaid(T0.AddHours(1)),
            [nameof(Transfer.FailPayout)] = t => t.FailPayout("Payout failed in test", T0.AddHours(1)),
            [nameof(Transfer.EscalateToManualReview)] = t => t.EscalateToManualReview("Escalated in test", T0.AddHours(1)),
            [nameof(Transfer.StartRefund)] = t => t.StartRefund("Refund started in test", T0.AddHours(1)),
            [nameof(Transfer.MarkRefunded)] = t => t.MarkRefunded(T0.AddHours(1))
        };

    private static Transfer CreateTransferInStatus(TransferStatus status)
    {
        var t = CreateSampleTransfer();

        switch (status)
        {
            case TransferStatus.Created:
                return t;
            case TransferStatus.Rejected:
                t.Reject("Rule rejected", T0.AddSeconds(1));
                return t;
            case TransferStatus.Cancelled:
                t.Cancel("Cancelled by sender", T0.AddSeconds(1));
                return t;
            case TransferStatus.PayinPending:
                t.StartPayin(T0.AddSeconds(1));
                return t;
            case TransferStatus.PayinFailed:
                t.StartPayin(T0.AddSeconds(1));
                t.FailPayin("Insufficient funds", T0.AddSeconds(2));
                return t;
            case TransferStatus.Submitted:
                t.StartPayin(T0.AddSeconds(1));
                t.MarkSubmitted(T0.AddSeconds(2));
                return t;
            case TransferStatus.PayoutPending:
                t.StartPayin(T0.AddSeconds(1));
                t.MarkSubmitted(T0.AddSeconds(2));
                t.DispatchPayout(T0.AddSeconds(3));
                return t;
            case TransferStatus.Paid:
                t.StartPayin(T0.AddSeconds(1));
                t.MarkSubmitted(T0.AddSeconds(2));
                t.DispatchPayout(T0.AddSeconds(3));
                t.MarkPaid(T0.AddSeconds(4));
                return t;
            case TransferStatus.PayoutFailed:
                t.StartPayin(T0.AddSeconds(1));
                t.MarkSubmitted(T0.AddSeconds(2));
                t.DispatchPayout(T0.AddSeconds(3));
                t.FailPayout("Partner rejected", T0.AddSeconds(4));
                return t;
            case TransferStatus.Refunding:
                t.StartPayin(T0.AddSeconds(1));
                t.MarkSubmitted(T0.AddSeconds(2));
                t.DispatchPayout(T0.AddSeconds(3));
                t.FailPayout("Partner rejected", T0.AddSeconds(4));
                t.StartRefund("Auto refund", T0.AddSeconds(5));
                return t;
            case TransferStatus.Refunded:
                t.StartPayin(T0.AddSeconds(1));
                t.MarkSubmitted(T0.AddSeconds(2));
                t.DispatchPayout(T0.AddSeconds(3));
                t.FailPayout("Partner rejected", T0.AddSeconds(4));
                t.StartRefund("Auto refund", T0.AddSeconds(5));
                t.MarkRefunded(T0.AddSeconds(6));
                return t;
            case TransferStatus.ManualReview:
                t.StartPayin(T0.AddSeconds(1));
                t.MarkSubmitted(T0.AddSeconds(2));
                t.DispatchPayout(T0.AddSeconds(3));
                t.EscalateToManualReview("Timed out", T0.AddSeconds(4));
                return t;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Unhandled transfer status.");
        }
    }

    private static Transfer ReachPayoutPending() => CreateTransferInStatus(TransferStatus.PayoutPending);

    private static Transfer CreateSampleTransfer() =>
        Transfer.Create(TransferId.New(), "sender-1", "recipient-1", Money.Of(100m, "USD"), "corr-1", T0);
}
