using TransferLab.Domain.Transfers;
using TransferLab.Domain.ValueObjects;

namespace TransferLab.Domain.Exceptions;

public sealed class InvalidTransferStateTransitionException : DomainException
{
    public TransferId TransferId { get; }
    public TransferStatus CurrentStatus { get; }
    public TransferStatus AttemptedStatus { get; }

    public InvalidTransferStateTransitionException(
        TransferId transferId,
        TransferStatus currentStatus,
        TransferStatus attemptedStatus)
        : base($"Transfer '{transferId}' cannot transition from '{currentStatus}' to '{attemptedStatus}'.")
    {
        TransferId = transferId;
        CurrentStatus = currentStatus;
        AttemptedStatus = attemptedStatus;
    }
}
