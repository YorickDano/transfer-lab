namespace TransferLab.Domain.Exceptions;

public sealed class CurrencyMismatchException : DomainException
{
    public string ExpectedCurrency { get; }
    public string ActualCurrency { get; }

    public CurrencyMismatchException(string expectedCurrency, string actualCurrency)
        : base($"Cannot operate on different currencies: expected '{expectedCurrency}', got '{actualCurrency}'.")
    {
        ExpectedCurrency = expectedCurrency;
        ActualCurrency = actualCurrency;
    }
}
