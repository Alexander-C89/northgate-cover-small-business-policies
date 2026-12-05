export type BusinessType = 'Office' | 'RetailShop' | 'Restaurant' | 'Workshop';
export type QuoteStatus = 'Draft' | 'PendingReview' | 'Approved' | 'Issued' | 'Expired';
export type PolicyDisplayStatus = 'Active' | 'Cancelled' | 'Expired';
export type PremiumMovementType = 'Issue' | 'Endorsement' | 'Cancellation';
export type PolicyVersionReason = 'Issue' | 'Endorsement';

export interface ApiErrorDetail {
  field?: string | null;
  message: string;
}

export interface ApiError {
  code: string;
  message: string;
  details: ApiErrorDetail[];
}

export interface Quote {
  id: string;
  quoteNumber: string;
  businessName: string;
  businessType: BusinessType;
  insuredValue: number;
  startDate: string;
  annualPremium: number;
  createdAtUtc: string;
  validUntilUtc: string;
  status: QuoteStatus;
  requiresReview: boolean;
  reviewNote?: string | null;
  issuedPolicyId?: string | null;
}

export interface PolicySummary {
  id: string;
  policyNumber: string;
  businessName: string;
  businessType: BusinessType;
  status: PolicyDisplayStatus;
  premiumInForce: number;
  termStartDate: string;
  termEndDate: string;
}

export interface PolicyVersion {
  versionNumber: number;
  effectiveDate: string;
  insuredValue: number;
  annualPremium: number;
  reason: PolicyVersionReason;
  createdAtUtc: string;
  createdBy: string;
}

export interface PremiumMovement {
  type: PremiumMovementType;
  effectiveDate: string;
  amount: number;
  reason: string;
  createdAtUtc: string;
  createdBy: string;
}

export interface PolicyDetail {
  id: string;
  policyNumber: string;
  quoteId: string;
  businessName: string;
  businessType: BusinessType;
  termStartDate: string;
  termEndDate: string;
  status: PolicyDisplayStatus;
  currentInsuredValue: number;
  premiumInForce: number;
  versions: PolicyVersion[];
  premiumMovements: PremiumMovement[];
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}
