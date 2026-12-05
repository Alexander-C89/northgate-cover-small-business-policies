using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Northgate.Api.Contracts;
using Northgate.Api.Data;
using Northgate.Api.Errors;
using Northgate.Domain;

namespace Northgate.Api.Services;

public class PolicyService(
    NorthgateDbContext db,
    IOptions<ReviewRulesOptions> reviewOptions,
    TimeProvider timeProvider)
{
    public const string Actor = "agent-demo";

    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<QuoteDto> CreateQuoteAsync(CreateQuoteRequest request, CancellationToken ct)
    {
        var details = new List<ApiErrorDetail>();
        if (string.IsNullOrWhiteSpace(request.BusinessName))
        {
            details.Add(new ApiErrorDetail("businessName", "Business name is required."));
        }

        if (request.InsuredValue < RatingEngine.MinInsuredValue || request.InsuredValue > RatingEngine.MaxInsuredValue)
        {
            details.Add(new ApiErrorDetail("insuredValue",
                $"Insured value must be between {RatingEngine.MinInsuredValue} and {RatingEngine.MaxInsuredValue}."));
        }

        var today = Today;
        if (request.StartDate < today || request.StartDate > today.AddDays(60))
        {
            details.Add(new ApiErrorDetail("startDate", "Start date must be today or up to 60 days ahead."));
        }

        if (!Enum.IsDefined(request.BusinessType))
        {
            details.Add(new ApiErrorDetail("businessType", "Invalid business type."));
        }

        if (details.Count > 0)
        {
            throw ApiException.Validation("One or more validation errors occurred.", details.ToArray());
        }

        var options = reviewOptions.Value;
        var premium = RatingEngine.CalculateAnnualPremium(request.BusinessType, request.InsuredValue);
        var requiresReview = ReviewRules.RequiresReview(request.BusinessType, request.InsuredValue, options);
        var now = UtcNow;

        var quote = new Quote
        {
            Id = Guid.NewGuid(),
            QuoteNumber = await NextNumberAsync("QTE", ct),
            BusinessName = request.BusinessName.Trim(),
            BusinessType = request.BusinessType,
            InsuredValue = RatingEngine.RoundMoney(request.InsuredValue),
            StartDate = request.StartDate,
            AnnualPremium = premium,
            CreatedAtUtc = now,
            ValidUntilUtc = now.AddDays(30),
            Status = requiresReview ? QuoteStatus.PendingReview : QuoteStatus.Draft,
            RequiresReview = requiresReview,
            ReviewNote = requiresReview
                ? ReviewRules.Describe(request.BusinessType, request.InsuredValue, options)
                : null
        };

        db.Quotes.Add(quote);
        await db.SaveChangesAsync(ct);
        return MapQuote(quote);
    }

    public async Task<QuoteDto> GetQuoteAsync(Guid id, CancellationToken ct)
    {
        var quote = await db.Quotes.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw ApiException.NotFound("Quote not found.");
        RefreshQuoteExpiry(quote);
        return MapQuote(quote);
    }

    public async Task<QuoteDto> ApproveQuoteAsync(Guid id, ApproveQuoteRequest request, CancellationToken ct)
    {
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw ApiException.NotFound("Quote not found.");

        EnsureQuoteNotExpired(quote);

        if (quote.Status != QuoteStatus.PendingReview)
        {
            throw ApiException.Conflict("QUOTE_NOT_PENDING_REVIEW", "Only quotes pending review can be approved.");
        }

        quote.Status = QuoteStatus.Approved;
        quote.ReviewNote = string.IsNullOrWhiteSpace(request.Reason)
            ? "Manual review approved"
            : request.Reason.Trim();

        await db.SaveChangesAsync(ct);
        return MapQuote(quote);
    }

    public async Task<PolicyDetailDto> IssueAsync(Guid quoteId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == quoteId, ct)
            ?? throw ApiException.NotFound("Quote not found.");

        EnsureQuoteNotExpired(quote);

        if (quote.Status == QuoteStatus.Issued || quote.IssuedPolicyId is not null)
        {
            throw ApiException.Conflict("QUOTE_ALREADY_ISSUED", "This quote has already been issued.");
        }

        if (quote.Status == QuoteStatus.PendingReview)
        {
            throw ApiException.Conflict("QUOTE_PENDING_REVIEW", "Quote must be approved before it can be issued.");
        }

        if (quote.Status is not (QuoteStatus.Draft or QuoteStatus.Approved))
        {
            throw ApiException.Conflict("QUOTE_NOT_ISSUABLE", $"Quote status {quote.Status} cannot be issued.");
        }

        var policyId = Guid.NewGuid();
        var claimed = await db.Quotes
            .Where(q => q.Id == quoteId && q.Status == quote.Status && q.IssuedPolicyId == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(q => q.Status, QuoteStatus.Issued)
                .SetProperty(q => q.IssuedPolicyId, policyId), ct);

        if (claimed != 1)
        {
            throw ApiException.Conflict("QUOTE_ALREADY_ISSUED", "This quote has already been issued.");
        }

        var now = UtcNow;
        var policy = new Policy
        {
            Id = policyId,
            PolicyNumber = await NextNumberAsync("POL", ct),
            QuoteId = quote.Id,
            BusinessName = quote.BusinessName,
            BusinessType = quote.BusinessType,
            TermStartDate = quote.StartDate,
            TermEndDate = RatingEngine.TermEndDate(quote.StartDate),
            Status = PolicyStatus.Active,
            CurrentInsuredValue = quote.InsuredValue,
            PremiumInForce = quote.AnnualPremium
        };

        policy.Versions.Add(new PolicyVersion
        {
            Id = Guid.NewGuid(),
            PolicyId = policy.Id,
            VersionNumber = 1,
            EffectiveDate = quote.StartDate,
            InsuredValue = quote.InsuredValue,
            AnnualPremium = quote.AnnualPremium,
            Reason = PolicyVersionReason.Issue,
            CreatedAtUtc = now,
            CreatedBy = Actor
        });

        policy.PremiumMovements.Add(new PremiumMovement
        {
            Id = Guid.NewGuid(),
            PolicyId = policy.Id,
            Type = PremiumMovementType.Issue,
            EffectiveDate = quote.StartDate,
            Amount = quote.AnnualPremium,
            Reason = "Policy issued from quote",
            CreatedAtUtc = now,
            CreatedBy = Actor
        });

        db.Policies.Add(policy);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return MapPolicy(policy, Today);
    }

    public async Task<PolicyDetailDto> GetPolicyAsync(Guid id, CancellationToken ct)
    {
        var policy = await db.Policies
            .Include(p => p.Versions)
            .Include(p => p.PremiumMovements)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw ApiException.NotFound("Policy not found.");

        if (ApplyDueChanges(policy, Today))
        {
            await db.SaveChangesAsync(ct);
        }

        return MapPolicy(policy, Today);
    }

    public async Task<PagedResult<PolicySummaryDto>> SearchAsync(
        string? q, PolicyDisplayStatus? status, int page, int pageSize, CancellationToken ct)
    {
        if (page < 1)
        {
            throw ApiException.Validation("Invalid paging.", new ApiErrorDetail("page", "Page must be >= 1."));
        }

        pageSize = Math.Clamp(pageSize <= 0 ? 10 : pageSize, 1, 50);
        var today = Today;
        await ApplyDueChangesAsync(today, ct);

        var query = db.Policies
            .Include(p => p.Versions)
            .Include(p => p.PremiumMovements)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.PolicyNumber.ToLower().Contains(term) ||
                p.BusinessName.ToLower().Contains(term));
        }

        query = status switch
        {
            PolicyDisplayStatus.Active => query.Where(p =>
                p.Status == PolicyStatus.Active && p.TermEndDate >= today),
            PolicyDisplayStatus.Cancelled => query.Where(p => p.Status == PolicyStatus.Cancelled),
            PolicyDisplayStatus.Expired => query.Where(p =>
                p.Status == PolicyStatus.Active && p.TermEndDate < today),
            _ => query
        };

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PolicyNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        var pageItems = items.Select(p => new PolicySummaryDto(
            p.Id,
            p.PolicyNumber,
            p.BusinessName,
            p.BusinessType,
            p.DisplayStatus(today),
            p.PremiumInForce,
            p.TermStartDate,
            p.TermEndDate)).ToList();
        return new PagedResult<PolicySummaryDto>(pageItems, page, pageSize, total);
    }

    public async Task<PolicyDetailDto> EndorseAsync(Guid policyId, CreateEndorsementRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw ApiException.Validation("Reason is required.", new ApiErrorDetail("reason", "Reason is required."));
        }

        if (request.InsuredValue < RatingEngine.MinInsuredValue || request.InsuredValue > RatingEngine.MaxInsuredValue)
        {
            throw ApiException.Validation("Invalid insured value.",
                new ApiErrorDetail("insuredValue",
                    $"Insured value must be between {RatingEngine.MinInsuredValue} and {RatingEngine.MaxInsuredValue}."));
        }

        var policy = await db.Policies
            .Include(p => p.Versions)
            .Include(p => p.PremiumMovements)
            .FirstOrDefaultAsync(p => p.Id == policyId, ct)
            ?? throw ApiException.NotFound("Policy not found.");

        ApplyDueChanges(policy, Today);
        EnsureActiveWithinTerm(policy, request.EffectiveDate);
        EnsureNoScheduledChange(policy, Today);

        var newPremium = RatingEngine.CalculateAnnualPremium(policy.BusinessType, request.InsuredValue);
        var movementAmount = RatingEngine.ProportionalAmount(
            newPremium - policy.PremiumInForce,
            policy.TermStartDate,
            policy.TermEndDate,
            request.EffectiveDate);

        var now = UtcNow;
        var nextVersion = policy.Versions.Max(v => v.VersionNumber) + 1;

        db.PolicyVersions.Add(new PolicyVersion
        {
            Id = Guid.NewGuid(),
            PolicyId = policy.Id,
            Policy = policy,
            VersionNumber = nextVersion,
            EffectiveDate = request.EffectiveDate,
            InsuredValue = RatingEngine.RoundMoney(request.InsuredValue),
            AnnualPremium = newPremium,
            Reason = PolicyVersionReason.Endorsement,
            CreatedAtUtc = now,
            CreatedBy = Actor
        });

        db.PremiumMovements.Add(new PremiumMovement
        {
            Id = Guid.NewGuid(),
            PolicyId = policy.Id,
            Policy = policy,
            Type = PremiumMovementType.Endorsement,
            EffectiveDate = request.EffectiveDate,
            Amount = movementAmount,
            Reason = request.Reason.Trim(),
            CreatedAtUtc = now,
            CreatedBy = Actor
        });

        if (request.EffectiveDate == Today)
        {
            policy.CurrentInsuredValue = RatingEngine.RoundMoney(request.InsuredValue);
            policy.PremiumInForce = newPremium;
        }

        await db.SaveChangesAsync(ct);
        return MapPolicy(policy, Today);
    }

    public async Task<PolicyDetailDto> CancelAsync(Guid policyId, CreateCancellationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw ApiException.Validation("Reason is required.", new ApiErrorDetail("reason", "Reason is required."));
        }

        var policy = await db.Policies
            .Include(p => p.Versions)
            .Include(p => p.PremiumMovements)
            .FirstOrDefaultAsync(p => p.Id == policyId, ct)
            ?? throw ApiException.NotFound("Policy not found.");

        ApplyDueChanges(policy, Today);
        EnsureActiveWithinTerm(policy, request.EffectiveDate);
        EnsureNoScheduledChange(policy, Today);

        var refund = RatingEngine.ProportionalAmount(
            -policy.PremiumInForce,
            policy.TermStartDate,
            policy.TermEndDate,
            request.EffectiveDate);

        var now = UtcNow;
        db.PremiumMovements.Add(new PremiumMovement
        {
            Id = Guid.NewGuid(),
            PolicyId = policy.Id,
            Policy = policy,
            Type = PremiumMovementType.Cancellation,
            EffectiveDate = request.EffectiveDate,
            Amount = refund,
            Reason = request.Reason.Trim(),
            CreatedAtUtc = now,
            CreatedBy = Actor
        });

        if (request.EffectiveDate == Today)
        {
            policy.Status = PolicyStatus.Cancelled;
            policy.CancelledAtUtc = now;
            policy.CancellationEffectiveDate = request.EffectiveDate;
            policy.PremiumInForce = 0m;
        }

        await db.SaveChangesAsync(ct);
        return MapPolicy(policy, Today);
    }

    private void EnsureActiveWithinTerm(Policy policy, DateOnly effectiveDate)
    {
        if (policy.Status == PolicyStatus.Cancelled)
        {
            throw ApiException.Conflict("POLICY_CANCELLED", "A cancelled policy cannot be changed.");
        }

        var today = Today;
        if (policy.TermEndDate < today)
        {
            throw ApiException.Conflict("POLICY_EXPIRED", "An expired policy cannot be changed.");
        }

        if (effectiveDate < today || effectiveDate < policy.TermStartDate || effectiveDate > policy.TermEndDate)
        {
            throw ApiException.Validation("Invalid effective date.",
                new ApiErrorDetail("effectiveDate", "Effective date must be today or later, within the term, and not before TermStartDate."));
        }
    }

    private static void EnsureNoScheduledChange(Policy policy, DateOnly today)
    {
        var hasFutureChange = policy.PremiumMovements.Any(movement =>
            movement.EffectiveDate > today && movement.Type is
                PremiumMovementType.Endorsement or PremiumMovementType.Cancellation);

        if (hasFutureChange)
        {
            throw ApiException.Conflict("POLICY_SCHEDULED_CHANGE", "A future policy change is already scheduled; cancel or resolve it before scheduling another change.");
        }
    }

    public async Task ApplyDueChangesAsync(DateOnly today, CancellationToken ct)
    {
        var policies = await db.Policies
            .Include(p => p.Versions)
            .Include(p => p.PremiumMovements)
            .Where(p => p.Status == PolicyStatus.Active)
            .ToListAsync(ct);

        var changed = false;
        foreach (var policy in policies)
        {
            changed |= ApplyDueChanges(policy, today);
        }

        if (changed)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    private static bool ApplyDueChanges(Policy policy, DateOnly today)
    {
        var changed = false;
        var dueCancellation = policy.PremiumMovements
            .Where(movement => movement.Type == PremiumMovementType.Cancellation && movement.EffectiveDate <= today)
            .OrderBy(movement => movement.EffectiveDate)
            .FirstOrDefault();

        if (dueCancellation is not null && policy.Status != PolicyStatus.Cancelled)
        {
            policy.Status = PolicyStatus.Cancelled;
            policy.CancelledAtUtc = dueCancellation.CreatedAtUtc;
            policy.CancellationEffectiveDate = dueCancellation.EffectiveDate;
            policy.PremiumInForce = 0m;
            changed = true;
        }

        if (policy.Status == PolicyStatus.Cancelled)
        {
            return changed;
        }

        foreach (var version in policy.Versions
                     .Where(version => version.Reason == PolicyVersionReason.Endorsement && version.EffectiveDate <= today)
                     .OrderBy(version => version.EffectiveDate)
                     .ThenBy(version => version.CreatedAtUtc))
        {
            policy.CurrentInsuredValue = version.InsuredValue;
            policy.PremiumInForce = version.AnnualPremium;
            changed = true;
        }

        return changed;
    }

    private void EnsureQuoteNotExpired(Quote quote)
    {
        if (UtcNow > quote.ValidUntilUtc || quote.Status == QuoteStatus.Expired)
        {
            quote.Status = QuoteStatus.Expired;
            throw ApiException.Conflict("QUOTE_EXPIRED", "Quote is no longer valid.");
        }
    }

    private void RefreshQuoteExpiry(Quote quote)
    {
        if (quote.Status is not (QuoteStatus.Issued or QuoteStatus.Expired) && UtcNow > quote.ValidUntilUtc)
        {
            quote.Status = QuoteStatus.Expired;
        }
    }

    private async Task<string> NextNumberAsync(string prefix, CancellationToken ct)
    {
        var year = Today.Year;
        var key = $"{prefix}-{year}";
        var sequence = await db.NumberSequences.FirstOrDefaultAsync(s => s.Name == key, ct);
        if (sequence is null)
        {
            sequence = new NumberSequence { Name = key, NextValue = 1 };
            db.NumberSequences.Add(sequence);
        }

        var value = sequence.NextValue;
        sequence.NextValue++;
        return $"{prefix}-{year}-{value:D6}";
    }

    private static QuoteDto MapQuote(Quote q) => new(
        q.Id,
        q.QuoteNumber,
        q.BusinessName,
        q.BusinessType,
        q.InsuredValue,
        q.StartDate,
        q.AnnualPremium,
        q.CreatedAtUtc,
        q.ValidUntilUtc,
        q.Status,
        q.RequiresReview,
        q.ReviewNote,
        q.IssuedPolicyId);

    private static PolicyDetailDto MapPolicy(Policy p, DateOnly today) => new(
        p.Id,
        p.PolicyNumber,
        p.QuoteId,
        p.BusinessName,
        p.BusinessType,
        p.TermStartDate,
        p.TermEndDate,
        p.DisplayStatus(today),
        p.CurrentInsuredValue,
        p.PremiumInForce,
        p.Versions.OrderBy(v => v.VersionNumber)
            .Select(v => new PolicyVersionDto(
                v.VersionNumber, v.EffectiveDate, v.InsuredValue, v.AnnualPremium,
                v.Reason, v.CreatedAtUtc, v.CreatedBy))
            .ToList(),
        p.PremiumMovements.OrderBy(m => m.CreatedAtUtc)
            .Select(m => new PremiumMovementDto(
                m.Type, m.EffectiveDate, m.Amount, m.Reason, m.CreatedAtUtc, m.CreatedBy))
            .ToList());
}
