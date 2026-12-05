# Northgate Cover — Specification

Written before implementation. Scope is intentionally cut for a ~4 hour delivery window.

## 1. Scope

### In scope (MVP)

| ID | Capability | Priority |
|----|------------|----------|
| R01 | Create quote and compute annual premium | Must |
| R02 | Issue policy from a valid, non-expired quote | Must |
| R03 | Endorse active policy (insured value change + proportional premium movement) | Must |
| R04 | Cancel active policy (proportional refund + premium movement) | Must |
| R05 | Policy detail: versions, premium movements, premium in force | Must |
| R06 | Search policies by number or business name, filter by status, paginate | Must |
| R07 | Quote review gate (rule below) visible to agent | Must |
| NFR1 | Immutable premium movements with actor, timestamp, reason | Must |
| NFR2 | Consistent machine-readable API errors shown in UI | Must |

### Out of scope

- Authentication / multi-agent identity (fixed actor `agent-demo`)
- Claims, billing, payments, documents
- Multi-tenancy, audit UI beyond policy history
- Soft deletes, quote listing/search UI (quotes reachable via create + issue flow)
- Production hardening (rate limits, secrets, HA)

### Assumptions

1. Single agent role; every mutating action attributed to `agent-demo`.
2. “Today” is the server UTC date (`DateOnly` from `DateTime.UtcNow`).
3. Day counts for proportional premium use inclusive remaining days from effective date through term end date (inclusive of both bounds).
4. Money is `decimal` with two decimals, euro, rounded half-away-from-zero.
5. Persistence: **SQLite** via EF Core — zero ops for a candidate demo, file-based, easy to reset; explained in README.
6. Policy number format: `POL-{yyyy}-{6-digit sequence}`.
7. Quote number format: `QTE-{yyyy}-{6-digit sequence}`.
8. A policy is **Expired** when `TermEndDate < today` and status is still Active at read time (computed status for search/detail; stored status remains Active until cancelled).

## 2. Domain model

### Enumerations

- `BusinessType`: `Office`, `RetailShop`, `Restaurant`, `Workshop`
- `QuoteStatus`: `Draft`, `PendingReview`, `Approved`, `Issued`, `Expired`
- `PolicyStatus`: `Active`, `Cancelled` (Expired is derived)
- `PremiumMovementType`: `Issue`, `Endorsement`, `Cancellation`
- `PolicyVersionReason`: `Issue`, `Endorsement`

### Entities

**Quote**

- Id (Guid), QuoteNumber, BusinessName, BusinessType, InsuredValue, StartDate
- AnnualPremium, CreatedAtUtc, ValidUntilUtc (CreatedAt + 30 days)
- Status, RequiresReview, ReviewNote
- IssuedPolicyId (nullable)

**Policy**

- Id, PolicyNumber, QuoteId, BusinessName, BusinessType
- TermStartDate, TermEndDate (= StartDate + 1 year − 1 day)
- Status (`Active` | `Cancelled`), CancelledAtUtc, CancellationEffectiveDate
- CurrentInsuredValue, PremiumInForce
- Versions[], PremiumMovements[]

**PolicyVersion**

- Id, PolicyId, VersionNumber (1..n), EffectiveDate
- InsuredValue, AnnualPremium, Reason, CreatedAtUtc, CreatedBy

**PremiumMovement**

- Id, PolicyId, Type, EffectiveDate, Amount (signed: + charge, − return/refund)
- Reason, CreatedAtUtc, CreatedBy
- Immutable after insert (no update/delete APIs)

## 3. Rating rules (executable)

```
rate = { Office: 1.20, RetailShop: 2.10, Restaurant: 3.40, Workshop: 4.50 }
premium = InsuredValue / 1000 * rate
if InsuredValue > 500_000: premium *= 1.10
premium = max(premium, 150.00)
round to 2 decimals
```

Validation: insured value ∈ [10_000, 2_000_000].

### Proportional amount

```
termDays = (TermEndDate - TermStartDate).Days + 1
remainingDays = (TermEndDate - effectiveDate).Days + 1
factor = remainingDays / termDays
movement = round((newAnnual - oldAnnual) * factor, 2)   // endorsement
refund   = round(-premiumInForce * factor, 2)            // cancellation
```

## 4. R07 — Quote review rule

**Rule (v1):** a quote **requires human review** before issue when **any** of:

1. Insured value **> 1_000_000**, or
2. Business type is **Restaurant** or **Workshop**.

When the rule matches: status = `PendingReview`, `RequiresReview = true`, and the agent sees a clear banner. Issue is rejected until the agent calls **Approve quote**. Approval sets status `Approved` and records reason `"Manual review approved"`.

**How to change the rule:** thresholds and business types live in `ReviewRulesOptions` (appsettings + strongly typed options). Changing config + restart updates behaviour without code change to endpoints. Documented in README.

## 5. Acceptance criteria (measurable)

### R01 — Quote

- Given valid inputs, POST returns 201 with annual premium matching rating rules (fixtures in tests).
- Start date < today or > today+60 → 400 `VALIDATION_ERROR`.
- Insured value out of range → 400.
- `ValidUntilUtc` = creation + 30 days.
- If review rule matches → `PendingReview` and `requiresReview: true`.

### R02 — Issue

- From `Approved` or non-review `Draft` valid quote → policy created, quote `Issued`, movement type `Issue` amount = annual premium.
- Expired quote / already issued / `PendingReview` → 409/422 with stable error code.
- One quote → at most one policy (enforced).

### R03 — Endorsement

- Active policy only; effective date ∈ [today, TermEndDate] and ≥ TermStartDate.
- New version, premium recalculated, proportional movement recorded.
- If effective date is today, insured value and premium change immediately; future dates remain scheduled.
- Cancelled policy → rejected; an already scheduled future change blocks another future change.

### R04 — Cancellation

- Active policy; effective date ∈ [today, TermEndDate] and ≥ TermStartDate.
- Refund movement; status becomes `Cancelled` immediately only when effective date is today.
- Future cancellations remain pending and are applied by the due-change worker/detail/search path.
- An already scheduled future change blocks another future change.

### R03/R04 — Due changes

- `Today` is the server UTC date.
- A background worker applies due endorsements/cancellations every 5 minutes.
- Policy detail and search apply due changes before returning and persist the resulting state.
- Scheduled movements remain append-only history and are immutable.

### R05 — History

- GET policy returns versions ordered by version number, movements ordered by created time, `premiumInForce`.

### R06 — Search

- Query by `q` matching policy number or business name (case-insensitive contains).
- Filter `status=Active|Cancelled|Expired`.
- `page` (1-based), `pageSize` default 10 max 50; response includes `totalCount`.

### NFR1

- Movements include `createdBy`, `createdAtUtc`, `reason`; no API mutates them.

### NFR2

- Error body:

```json
{
  "code": "QUOTE_EXPIRED",
  "message": "Human readable message",
  "details": [ { "field": "startDate", "message": "..." } ]
}
```

HTTP: 400 validation, 404 not found, 409 conflict / business rule.

## 6. API contract

Base URL: `http://localhost:5080`  
CORS: allow `http://localhost:4200`

### Quotes

| Method | Path | Description |
|--------|------|-------------|
| POST | `/api/quotes` | Create quote |
| GET | `/api/quotes/{id}` | Get quote |
| POST | `/api/quotes/{id}/approve` | Approve pending review |
| POST | `/api/quotes/{id}/issue` | Issue policy |

**POST /api/quotes** body:

```json
{
  "businessName": "string",
  "businessType": "Office|RetailShop|Restaurant|Workshop",
  "insuredValue": 100000.00,
  "startDate": "2026-04-01"
}
```

**POST /api/quotes/{id}/approve** body: `{ "reason": "optional string" }`

**POST /api/quotes/{id}/issue** body: `{}`

### Policies

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/policies/{id}` | Detail + history |
| GET | `/api/policies?q=&status=&page=&pageSize=` | Search |
| POST | `/api/policies/{id}/endorsements` | Endorse |
| POST | `/api/policies/{id}/cancellations` | Cancel |

**Endorsement body:**

```json
{ "insuredValue": 200000.00, "effectiveDate": "2026-06-01", "reason": "Increase cover" }
```

**Cancellation body:**

```json
{ "effectiveDate": "2026-06-01", "reason": "Business closed" }
```

## 7. Frontend screens

1. **New quote** — form + premium result + review banner + Approve / Issue actions.
2. **Policy search** — query, status filter, pagination, navigate to detail.
3. **Policy detail** — header, versions table, movements table, Endorse / Cancel forms.

Stack: Angular (standalone components), HttpClient, reactive forms. No auth UI.

## 8. Tests

- Backend unit tests: rating engine + proportional calc + review rule.
- Backend API tests: create quote, issue happy path, reject expired/pending, endorsement & cancellation movements.
- Frontend: smoke unit test for premium display / error mapper if time allows; otherwise document deferral in README.

## 9. Explicit cuts if time runs short

1. Frontend polish / responsive design.
2. Quote list page.
3. Frontend e2e.
4. Derived Expired background job (compute on read only).
