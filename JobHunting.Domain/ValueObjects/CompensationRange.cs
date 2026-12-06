using JobHunting.Domain.Exceptions;

namespace JobHunting.Domain.ValueObjects;

public sealed record CompensationRange
{
    private CompensationRange() { }
    public CompensationKind Kind { get; private init; }
    public decimal? Minimum { get; private init; }
    public decimal? Maximum { get; private init; }
    public decimal? FixedAmount { get; private init; }
    public decimal? Allowance { get; private init; }
    public string? Currency { get; private init; }
    public CompensationPeriod? Period { get; private init; }

    public static CompensationRange Undisclosed() => new() { Kind = CompensationKind.Undisclosed };
    public static CompensationRange Unpaid() => new() { Kind = CompensationKind.Unpaid };
    public static CompensationRange Paid(decimal? minimum, decimal? maximum, decimal? fixedAmount,
        decimal? allowance, string currency, CompensationPeriod period)
    {
        if (!Enum.IsDefined(period)) throw new DomainException("Invalid compensation period");
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3 || !currency.Trim().All(char.IsLetter))
            throw new DomainException("A three-letter currency code is required");
        if (new[] { minimum, maximum, fixedAmount, allowance }.Any(x => x < 0))
            throw new DomainException("Compensation cannot be negative");
        if (minimum is not null && maximum is not null && minimum > maximum)
            throw new DomainException("Minimum compensation cannot exceed maximum");
        if (fixedAmount is not null && (minimum is not null || maximum is not null))
            throw new DomainException("Fixed compensation cannot also be a range");
        if (minimum is null && maximum is null && fixedAmount is null && allowance is null)
            throw new DomainException("Paid compensation requires an amount or allowance");
        return new() { Kind = CompensationKind.Paid, Minimum = minimum, Maximum = maximum,
            FixedAmount = fixedAmount, Allowance = allowance, Currency = currency.Trim().ToUpperInvariant(), Period = period };
    }
}
