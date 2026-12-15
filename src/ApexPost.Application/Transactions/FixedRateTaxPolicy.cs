using ApexPost.Domain.ValueObjects;

namespace ApexPost.Application.Transactions;

/// <summary>Explicit caller-supplied tax policy; it does not define a production rate.</summary>
public sealed class FixedRateTaxPolicy : ITaxPolicy
{
    private readonly decimal _rate;
    public FixedRateTaxPolicy(decimal rate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rate);
        _rate = rate;
    }
    public Money Calculate(Money subtotal)
    {
        ArgumentNullException.ThrowIfNull(subtotal);
        return new Money(subtotal.Amount * _rate).RoundedToCents;
    }
}
