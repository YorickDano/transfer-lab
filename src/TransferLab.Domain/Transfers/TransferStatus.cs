namespace TransferLab.Domain.Transfers;

public enum TransferStatus
{
    Created,
    Rejected,
    Cancelled,
    PayinPending,
    PayinFailed,
    Submitted,
    PayoutPending,
    Paid,
    PayoutFailed,
    Refunding,
    Refunded,
    ManualReview
}
