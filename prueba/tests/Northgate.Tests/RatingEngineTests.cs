using Northgate.Domain;

namespace Northgate.Tests;

public class RatingEngineTests
{
    [Fact]
    public void Applies_minimum_premium_floor()
    {
        // 100_000 / 1000 * 1.20 = 120 -> floor 150
        Assert.Equal(150.00m, RatingEngine.CalculateAnnualPremium(BusinessType.Office, 100_000m));
    }

    [Theory]
    [InlineData(BusinessType.Office, 200_000, 240.00)]
    [InlineData(BusinessType.RetailShop, 100_000, 210.00)]
    [InlineData(BusinessType.Restaurant, 100_000, 340.00)]
    [InlineData(BusinessType.Workshop, 100_000, 450.00)]
    public void Calculates_base_premium(BusinessType type, decimal insured, decimal expected)
    {
        Assert.Equal(expected, RatingEngine.CalculateAnnualPremium(type, insured));
    }

    [Fact]
    public void Applies_large_value_loading_above_500k()
    {
        // 600_000 / 1000 * 1.20 = 720; * 1.10 = 792
        Assert.Equal(792.00m, RatingEngine.CalculateAnnualPremium(BusinessType.Office, 600_000m));
    }

    [Fact]
    public void Proportional_endorsement_uses_remaining_days()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 12, 31);
        var effective = new DateOnly(2026, 7, 1);
        var amount = RatingEngine.ProportionalAmount(100m, start, end, effective);
        Assert.Equal(50.41m, amount);
    }

    [Fact]
    public void Proportional_amount_on_term_start_uses_the_full_term()
    {
        var start = new DateOnly(2026, 4, 10);
        var end = RatingEngine.TermEndDate(start);

        Assert.Equal(240.00m, RatingEngine.ProportionalAmount(240m, start, end, start));
    }

    [Fact]
    public void Proportional_amount_on_last_term_day_uses_one_day()
    {
        var start = new DateOnly(2026, 4, 10);
        var end = RatingEngine.TermEndDate(start);

        Assert.Equal(0.66m, RatingEngine.ProportionalAmount(240m, start, end, end));
    }

    [Fact]
    public void Term_end_is_day_before_anniversary()
    {
        Assert.Equal(new DateOnly(2027, 3, 14), RatingEngine.TermEndDate(new DateOnly(2026, 3, 15)));
    }

    [Fact]
    public void Leap_day_term_ends_day_before_the_adjusted_anniversary()
    {
        Assert.Equal(new DateOnly(2025, 2, 27), RatingEngine.TermEndDate(new DateOnly(2024, 2, 29)));
    }
}
