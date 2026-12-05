namespace Northgate.Domain;

public sealed class ReviewRulesOptions
{
    public const string SectionName = "ReviewRules";

    public decimal InsuredValueThreshold { get; set; } = 1_000_000m;

    public List<string> BusinessTypesRequiringReview { get; set; } =
    [
        nameof(BusinessType.Restaurant),
        nameof(BusinessType.Workshop)
    ];
}

public static class ReviewRules
{
    public static bool RequiresReview(BusinessType businessType, decimal insuredValue, ReviewRulesOptions options)
    {
        if (insuredValue > options.InsuredValueThreshold)
        {
            return true;
        }

        var typeName = businessType.ToString();
        return options.BusinessTypesRequiringReview
            .Any(t => string.Equals(t, typeName, StringComparison.OrdinalIgnoreCase));
    }

    public static string Describe(BusinessType businessType, decimal insuredValue, ReviewRulesOptions options)
    {
        var reasons = new List<string>();
        if (insuredValue > options.InsuredValueThreshold)
        {
            reasons.Add($"insured value exceeds {options.InsuredValueThreshold:0.##}");
        }

        var typeName = businessType.ToString();
        if (options.BusinessTypesRequiringReview.Any(t => string.Equals(t, typeName, StringComparison.OrdinalIgnoreCase)))
        {
            reasons.Add($"business type {typeName} requires review");
        }

        return reasons.Count == 0
            ? "No review required"
            : "Review required: " + string.Join("; ", reasons);
    }
}
