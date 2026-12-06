using TransferLab.Domain.Exceptions;

namespace TransferLab.Domain.ValueObjects;

public sealed record TransferId
{
    public Guid Value { get; }

    private TransferId(Guid value)
    {
        Value = value;
    }

    public static TransferId New() => new(Guid.NewGuid());

    public static TransferId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new DomainException("TransferId cannot be empty.");
        }

        return new TransferId(value);
    }

    public override string ToString() => Value.ToString();
}
