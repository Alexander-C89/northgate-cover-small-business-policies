namespace Northgate.Domain;

public class Quote
{
    public Guid Id { get; set; }
    public string QuoteNumber { get; set; } = string.Empty;
    public string BusinessName { get; set; } = string.Empty;
    public BusinessType BusinessType { get; set; }
    public decimal InsuredValue { get; set; }
    public DateOnly StartDate { get; set; }
    public decimal AnnualPremium { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ValidUntilUtc { get; set; }
    public QuoteStatus Status { get; set; }
    public bool RequiresReview { get; set; }
    public string? ReviewNote { get; set; }
    public Guid? IssuedPolicyId { get; set; }
}

public class Policy
{
    public Guid Id { get; set; }
    public string PolicyNumber { get; set; } = string.Empty;
    public Guid QuoteId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public BusinessType BusinessType { get; set; }
    public DateOnly TermStartDate { get; set; }
    public DateOnly TermEndDate { get; set; }
    public PolicyStatus Status { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public DateOnly? CancellationEffectiveDate { get; set; }
    public decimal CurrentInsuredValue { get; set; }
    public decimal PremiumInForce { get; set; }
    public List<PolicyVersion> Versions { get; set; } = [];
    public List<PremiumMovement> PremiumMovements { get; set; } = [];

    public PolicyDisplayStatus DisplayStatus(DateOnly today)
    {
        if (Status == PolicyStatus.Cancelled)
        {
            return PolicyDisplayStatus.Cancelled;
        }

        return TermEndDate < today ? PolicyDisplayStatus.Expired : PolicyDisplayStatus.Active;
    }
}

public class PolicyVersion
{
    public Guid Id { get; set; }
    public Guid PolicyId { get; set; }
    public Policy? Policy { get; set; }
    public int VersionNumber { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public decimal InsuredValue { get; set; }
    public decimal AnnualPremium { get; set; }
    public PolicyVersionReason Reason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public class PremiumMovement
{
    public Guid Id { get; set; }
    public Guid PolicyId { get; set; }
    public Policy? Policy { get; set; }
    public PremiumMovementType Type { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public class NumberSequence
{
    public string Name { get; set; } = string.Empty;
    public int NextValue { get; set; }
}
