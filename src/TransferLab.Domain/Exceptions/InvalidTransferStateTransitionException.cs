using TransferLab.Domain.Transfers;
using TransferLab.Domain.ValueObjects;

namespace TransferLab.Domain.Exceptions;

public sealed class InvalidTransferStateTransitionException : DomainException
{
    public TransferId TransferId { get; }
    public TransferStatus CurrentStatus { get; }
    public string AttemptedAction { get; }

    public InvalidTransferStateTransitionException(
        TransferId transferId,
        TransferStatus currentStatus,
        string attemptedAction)
        : base($"Transfer '{transferId}' cannot execute '{attemptedAction}' from status '{currentStatus}'.")
    {
        TransferId = transferId;
        CurrentStatus = currentStatus;
        AttemptedAction = attemptedAction;
    }
}
