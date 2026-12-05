using Northgate.Domain;

namespace Northgate.Tests;

public class ReviewRulesTests
{
    private readonly ReviewRulesOptions _options = new();

    [Fact]
    public void High_value_requires_review()
    {
        Assert.True(ReviewRules.RequiresReview(BusinessType.Office, 1_000_000.01m, _options));
    }

    [Fact]
    public void Restaurant_requires_review()
    {
        Assert.True(ReviewRules.RequiresReview(BusinessType.Restaurant, 50_000m, _options));
    }

    [Fact]
    public void Office_below_threshold_does_not()
    {
        Assert.False(ReviewRules.RequiresReview(BusinessType.Office, 100_000m, _options));
    }
}
