using Northgate.Domain;

namespace Northgate.Api.Contracts;

public record CreateQuoteRequest(
    string BusinessName,
    BusinessType BusinessType,
    decimal InsuredValue,
    DateOnly StartDate);

public record ApproveQuoteRequest(string? Reason);

public record CreateEndorsementRequest(
    decimal InsuredValue,
    DateOnly EffectiveDate,
    string Reason);

public record CreateCancellationRequest(
    DateOnly EffectiveDate,
    string Reason);

public record QuoteDto(
    Guid Id,
    string QuoteNumber,
    string BusinessName,
    BusinessType BusinessType,
    decimal InsuredValue,
    DateOnly StartDate,
    decimal AnnualPremium,
    DateTime CreatedAtUtc,
    DateTime ValidUntilUtc,
    QuoteStatus Status,
    bool RequiresReview,
    string? ReviewNote,
    Guid? IssuedPolicyId);

public record PolicySummaryDto(
    Guid Id,
    string PolicyNumber,
    string BusinessName,
    BusinessType BusinessType,
    PolicyDisplayStatus Status,
    decimal PremiumInForce,
    DateOnly TermStartDate,
    DateOnly TermEndDate);

public record PolicyVersionDto(
    int VersionNumber,
    DateOnly EffectiveDate,
    decimal InsuredValue,
    decimal AnnualPremium,
    PolicyVersionReason Reason,
    DateTime CreatedAtUtc,
    string CreatedBy);

public record PremiumMovementDto(
    PremiumMovementType Type,
    DateOnly EffectiveDate,
    decimal Amount,
    string Reason,
    DateTime CreatedAtUtc,
    string CreatedBy);

public record PolicyDetailDto(
    Guid Id,
    string PolicyNumber,
    Guid QuoteId,
    string BusinessName,
    BusinessType BusinessType,
    DateOnly TermStartDate,
    DateOnly TermEndDate,
    PolicyDisplayStatus Status,
    decimal CurrentInsuredValue,
    decimal PremiumInForce,
    IReadOnlyList<PolicyVersionDto> Versions,
    IReadOnlyList<PremiumMovementDto> PremiumMovements);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
