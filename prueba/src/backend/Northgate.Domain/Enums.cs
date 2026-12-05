namespace Northgate.Domain;

public enum BusinessType
{
    Office = 0,
    RetailShop = 1,
    Restaurant = 2,
    Workshop = 3
}

public enum QuoteStatus
{
    Draft = 0,
    PendingReview = 1,
    Approved = 2,
    Issued = 3,
    Expired = 4
}

public enum PolicyStatus
{
    Active = 0,
    Cancelled = 1
}

public enum PremiumMovementType
{
    Issue = 0,
    Endorsement = 1,
    Cancellation = 2
}

public enum PolicyVersionReason
{
    Issue = 0,
    Endorsement = 1
}

public enum PolicyDisplayStatus
{
    Active = 0,
    Cancelled = 1,
    Expired = 2
}
