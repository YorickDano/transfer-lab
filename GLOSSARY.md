# TransferLab

A money transfer platform that moves funds from a **Sender** to a **Recipient** across two stages: collecting money via **Pay-in** and delivering it through a **Payout Partner** via **Pay-out**.

## Language

### Core Concepts

**Transfer**:
A single request to move **Money** from a **Sender** to a **Recipient**.
_Avoid_: Payment, transaction, order

**Money**:
An exact monetary amount paired with an ISO-4217 currency code.
_Avoid_: Price, balance, value

**Sender**:
The party funding a **Transfer** during **Pay-in**.
_Avoid_: Payer, customer, client

**Recipient**:
The party receiving the funds of a **Transfer** during **Pay-out**.
_Avoid_: Payee, beneficiary

**Pay-in**:
The stage where the platform collects the **Transfer** amount from the **Sender**.
_Avoid_: Funds reservation, deposit, charge

**Pay-out**:
The stage where a **Payout Partner** delivers the **Transfer** amount to the **Recipient**.
_Avoid_: Disbursement, withdrawal, settlement

**Payout Partner**:
An external provider responsible for executing **Pay-out** to the **Recipient**.
_Avoid_: Vendor, gateway, bank

**Refund**:
The return of collected **Pay-in** funds back to the **Sender** when a **Transfer** cannot be completed after reaching **Submitted**.
_Avoid_: Reversal, chargeback, rollback

### Transfer Lifecycle

**Created**:
A **Transfer** has been accepted into the system, and **Pay-in** has not started yet.
_Avoid_: New, Draft, Initiated

**Rejected**:
A **Transfer** was declined by validation or business rules before **Pay-in** started. Terminal state.
_Avoid_: Declined, Invalid

**Cancelled**:
A **Transfer** was cancelled before **Pay-in** began; no **Refund** is needed. Terminal state.
_Avoid_: Aborted, Voided

**PayinPending**:
A **Pay-in** request has been issued to collect money from the **Sender**, awaiting confirmation.
_Avoid_: FundsReserving, PayingIn

**PayinFailed**:
**Pay-in** could not collect funds from the **Sender**; no **Refund** is needed. Terminal state.
_Avoid_: FundsReservationFailed, ChargeFailed

**Submitted**:
**Pay-in** succeeded and the platform holds the **Sender**'s funds, while **Pay-out** to the **Recipient** has not yet completed.
_Avoid_: FundsReserved, Funded, Accepted

**PayoutPending**:
A **Pay-out** request has been dispatched to a **Payout Partner**, awaiting confirmation.
_Avoid_: PayoutDispatched, PayingOut

**Paid**:
The **Payout Partner** confirmed that the **Recipient** received the funds. Terminal state.
_Avoid_: PaidOut, Completed, Settled

**PayoutFailed**:
The **Payout Partner** explicitly rejected **Pay-out**; the **Transfer** must proceed to **Refunding**.
_Avoid_: DeliveryFailed

**Refunding**:
A **Refund** of collected **Pay-in** funds back to the **Sender** is in progress.
_Avoid_: Compensating, Reversing

**Refunded**:
Collected **Pay-in** funds have been returned to the **Sender**. Terminal state.
_Avoid_: Compensated, Reversed

**ManualReview**:
A **Transfer** whose **Pay-out** or **Refund** outcome is uncertain (for example, due to a timeout) and requires human reconciliation before moving to **Paid**, **Refunding**, or retrying **PayoutPending**.
_Avoid_: TimedOut, Suspended, Held
