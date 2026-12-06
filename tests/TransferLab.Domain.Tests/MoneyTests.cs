using TransferLab.Domain.Exceptions;
using TransferLab.Domain.ValueObjects;
using Xunit;

namespace TransferLab.Domain.Tests;

public class MoneyTests
{
    [Fact]
    public void Money_normalizes_currency_to_uppercase_and_compares_by_value()
    {
        var lower = Money.Of(100.50m, "usd");
        var upper = Money.Of(100.50m, "USD");

        Assert.Equal(100.50m, lower.Amount);
        Assert.Equal("USD", lower.Currency);
        Assert.Equal(upper, lower);
    }

    [Fact]
    public void Money_allows_zero_amount()
    {
        var zero = Money.Of(0m, "EUR");

        Assert.Equal(0m, zero.Amount);
        Assert.Equal("EUR", zero.Currency);
    }

    [Fact]
    public void Money_rejects_negative_amount()
    {
        Assert.Throws<DomainException>(() => Money.Of(-0.01m, "USD"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("123")]
    [InlineData("US1")]
    [InlineData("РУБ")]
    [InlineData("AAA")]
    [InlineData("ZZZ")]
    [InlineData("XYZ")]
    public void Money_rejects_invalid_currency_code(string invalidCurrency)
    {
        Assert.Throws<DomainException>(() => Money.Of(10m, invalidCurrency));
    }

    [Fact]
    public void Money_adds_amounts_in_same_currency_without_floating_point_drift()
    {
        var a = Money.Of(0.1m, "USD");
        var b = Money.Of(0.2m, "USD");

        var total = a.Add(b);

        Assert.Equal(Money.Of(0.3m, "USD"), total);
    }

    [Fact]
    public void Money_subtracts_amounts_in_same_currency_down_to_zero()
    {
        var initialAmount = Money.Of(50.25m, "EUR");
        var fee = Money.Of(50.25m, "EUR");

        var remaining = initialAmount.Subtract(fee);

        Assert.Equal(Money.Of(0m, "EUR"), remaining);
    }

    [Fact]
    public void Money_rejects_adding_different_currencies()
    {
        var usd = Money.Of(10m, "USD");
        var eur = Money.Of(10m, "EUR");

        var ex = Assert.Throws<CurrencyMismatchException>(() => usd.Add(eur));

        Assert.Equal("USD", ex.ExpectedCurrency);
        Assert.Equal("EUR", ex.ActualCurrency);
    }

    [Fact]
    public void Money_rejects_subtracting_different_currencies()
    {
        var usd = Money.Of(10m, "USD");
        var eur = Money.Of(5m, "EUR");

        Assert.Throws<CurrencyMismatchException>(() => usd.Subtract(eur));
    }

    [Fact]
    public void Money_rejects_subtraction_resulting_in_negative_amount()
    {
        var smaller = Money.Of(10m, "USD");
        var larger = Money.Of(10.01m, "USD");

        Assert.Throws<DomainException>(() => smaller.Subtract(larger));
    }
}
