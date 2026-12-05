namespace Northgate.Domain;

public static class RatingEngine
{
    public const decimal MinInsuredValue = 10_000m;
    public const decimal MaxInsuredValue = 2_000_000m;
    public const decimal LargeValueThreshold = 500_000m;
    public const decimal LargeValueLoading = 0.10m;
    public const decimal MinimumPremium = 150.00m;

    private static readonly IReadOnlyDictionary<BusinessType, decimal> Rates = new Dictionary<BusinessType, decimal>
    {
        [BusinessType.Office] = 1.20m,
        [BusinessType.RetailShop] = 2.10m,
        [BusinessType.Restaurant] = 3.40m,
        [BusinessType.Workshop] = 4.50m
    };

    public static decimal CalculateAnnualPremium(BusinessType businessType, decimal insuredValue)
    {
        if (insuredValue < MinInsuredValue || insuredValue > MaxInsuredValue)
        {
            throw new ArgumentOutOfRangeException(nameof(insuredValue),
                $"Insured value must be between {MinInsuredValue} and {MaxInsuredValue}.");
        }

        if (!Rates.TryGetValue(businessType, out var rate))
        {
            throw new ArgumentOutOfRangeException(nameof(businessType));
        }

        var premium = insuredValue / 1000m * rate;
        if (insuredValue > LargeValueThreshold)
        {
            premium *= 1m + LargeValueLoading;
        }

        premium = Math.Max(premium, MinimumPremium);
        return RoundMoney(premium);
    }

    public static int TermDays(DateOnly termStart, DateOnly termEnd) =>
        termEnd.DayNumber - termStart.DayNumber + 1;

    public static int RemainingDays(DateOnly effectiveDate, DateOnly termEnd) =>
        termEnd.DayNumber - effectiveDate.DayNumber + 1;

    public static decimal ProportionalAmount(decimal annualDifference, DateOnly termStart, DateOnly termEnd, DateOnly effectiveDate)
    {
        var termDays = TermDays(termStart, termEnd);
        var remaining = RemainingDays(effectiveDate, termEnd);
        if (termDays <= 0 || remaining < 0)
        {
            throw new ArgumentException("Invalid term or effective date for proportional calculation.");
        }

        var factor = (decimal)remaining / termDays;
        return RoundMoney(annualDifference * factor);
    }

    public static DateOnly TermEndDate(DateOnly startDate) => startDate.AddYears(1).AddDays(-1);

    public static decimal RoundMoney(decimal amount) =>
        Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
