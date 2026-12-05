# Technical Assessment — Submission

This repository is your submission. Fill in this README, the questionnaire answers, and the technical exercise, then send us the repository URL.

## Before you start

- **The repository will be public.** Do not include any confidential information, in particular nothing that belongs to your current or previous employers.
- **Do not include your CV** or personal data (phone, address, national ID). Your CV is sent to us separately.
- **AI use.** The questionnaire is solved individually and without AI tools. The technical exercise requires AI tools, working from a specification. Declare what you used in the sections below.
- You are responsible for everything you deliver. In the interview you will be asked to explain it.

## What to deliver and where

| Part | Where | Indicative time |
|------|-------|-----------------|
| Questionnaire (16 scenarios) | Answers go in `cuestionario/respuestas.md`; the scenarios are in `cuestionario/PREGUNTAS.md` | 2-3 hours |
| Technical exercise | Statement in `prueba/ENUNCIADO.md`; your specification in `prueba/especificacion/`, backend code in `prueba/src/backend/`, frontend code in `prueba/src/frontend/`, tests in `prueba/tests/` | about 4 hours |
| This README | Complete every section below | included above |
| **Total** | | **about 6-7 hours** |

Use your own pace: commit as you work. Your commit history is part of what we read.

---

## AI tools used

- **Cursor (Composer / agent)** — drafted the specification (`prueba/especificacion/SPEC.md`), scaffolding of the .NET solution and Angular app, domain rating/review logic, API controllers/service, EF Core persistence, xUnit tests, and Angular screens (quote, search, policy detail). Also used to iterate on package version mismatches (EF Core 11 vs net9) and to wire CORS/error format.
- **GitHub Copilot in VS Code** — follow-up improvements: server-side policy filtering/pagination, atomic at-most-once quote issuance, boundary/concurrency API tests, quote-date form tests, Angular API proxy, and action feedback in policy screens.
- **Questionnaire answers** — authored by the candidate.
- **Angular CLI (`@angular/cli@19`)** — project scaffold only (not an LLM).

## Specification summary

Scope: agent-facing quote → issue → endorse/cancel → history/search for Northgate Cover, Angular SPA calling a .NET 9 Web API with SQLite.

Main requirements covered: R01–R07, NFR1–NFR2. Assumptions: single actor `agent-demo`, UTC “today”, proportional premium by remaining inclusive days, money rounded half-away-from-zero to 2 decimals. **R07:** review required if insured value > 1,000,000 or business type is Restaurant/Workshop; configurable via `ReviewRules` in `appsettings.json`. Full contract and acceptance criteria: `prueba/especificacion/SPEC.md`.

## Decisions taken

- **SQLite + EF Core** — zero external infrastructure for a public candidate repo; easy wipe/recreate; enough for correctness demos. Would move to SQL Server in a real deployment.
- **Domain library (`Northgate.Domain`)** for rating, term math, and review rules so they are unit-tested without HTTP.
- **Single `PolicyService`** orchestration layer for the exercise timebox (clearer than many small services here).
- **At-most-once quote issuance** — conditional status transition in a transaction plus the unique `Policy.QuoteId` index protects against concurrent requests.
- **Immutable premium movements** as append-only rows; no update/delete endpoints.
- **Expired policy status computed on read** from term end vs today (no background job).
- **Angular standalone components + HttpClient**, three screens matching the agent flow.
- **Consistent `ApiErrorResponse`** via middleware and automatic model-state validation for business and validation failures.
- **Future-dated R03/R04 changes** preserve current insured value, premium and status until the effective date. On detail/search reads, due changes are applied using the server UTC date; future endorsements and cancellations are stored in the append-only history.
- **No overlapping scheduled changes**: a future endorsement blocks a future cancellation and vice versa. Operations must have an effective date between the policy term start and term end, inclusive.

## Options discarded

- **SQL Server / PostgreSQL** — better for production, heavier for reviewers cloning the repo.
- **Minimal APIs only / no EF** — rejected; controllers + EF keep the contract explicit and persistence honest.
- **NgRx / complex state library** — three screens; services + component state are enough.
- **Quote search UI** — cut for time; quotes are created and issued from the quote screen.
- **Frontend e2e / Playwright** — deferred; backend API flow tests cover the critical path.

## Corrections made to AI output

- AI/`dotnet add` pulled **EF Core 11 / Mvc.Testing 11**, incompatible with **net9.0** → pinned packages to **9.0.6**.
- Angular CLI created the app in the wrong folder (`northgate-ui` at repo root) → moved under `prueba/src/frontend/`.
- First rating unit-test fixture expected Office/100k = 120.00 and ignored the **150.00 floor** → corrected assertions.
- Default Angular app shell/spec still referenced the CLI welcome template → replaced with Northgate shell and a minimal smoke test.
- Ensured issue is blocked while `PendingReview` and only allowed after approve (review gate had to match SPEC, not “issue always”).
- Added SQL-side status filtering/count/paging and a concurrent issuance guard after reviewing the acceptance criteria against the implementation.
- Corrected temporal handling after identifying that the original implementation changed in-force values and status immediately, even for future effective dates. Added term-start validation and deferred due-change application.
- Unified automatic `[ApiController]` model-state errors with the same `ApiErrorResponse` contract used by middleware and business exceptions.

## How to run the tests

### Backend (unit + API)

From a clean checkout:

```bash
dotnet test "prueba/src/backend/Northgate.sln"
```

Tests live in `prueba/tests/Northgate.Tests` (referenced by the solution). They cover rating, inclusive term boundaries, leap-day term end, expired-policy pagination, concurrent quote issuance, last-day cancellation, review rules, HTTP quote → issue → endorse → cancel flow, future endorsements/cancellations, due changes visible in detail/search, effective dates before term start, overlapping scheduled changes, and the common HTTP error contract (400/404/409/500).

### Frontend

```bash
cd prueba/src/frontend
npm install
npm test -- --watch=false --browsers=ChromeHeadless
```

Frontend tests cover the application shell and quote start-date validation boundaries.

### Run backend and frontend together

1. Backend:

```bash
cd prueba/src/backend/Northgate.Api
dotnet run --launch-profile http
```

API listens on **http://localhost:5080**. SQLite file `northgate.db` is created next to the API on first run.

2. Frontend (second terminal):

```bash
cd prueba/src/frontend
npm install
npm start
```

Open **http://localhost:4200**. The Angular dev server proxies `/api` requests to **http://localhost:5080**. Use **New quote** then **Policies**.

## Observations

- Questionnaire answer content was supplied by the candidate; see the AI-use disclosure above for the clerical transcription caveat.
- No authentication; actor is fixed.
- Expired status is derived at read time; status filtering, `totalCount`, and pagination are applied by SQLite before results are materialized.
- Future-dated endorsements and cancellations are scheduled rather than applied immediately. A hosted worker applies due changes every 5 minutes using the server UTC date; detail and search also apply and persist due changes immediately. A future change is limited to one scheduled operation at a time; overlapping schedules are rejected.
- Effective dates must be in `[today, TermEndDate]` and not before `TermStartDate`.
- API validation and business failures use `code`, `message`, and `details`; unexpected exceptions return a generic `INTERNAL_ERROR` response without stack or exception data.
- No migrations folder — `EnsureCreated` for simplicity; replace with migrations for real environments.
- With more time: quote list, end-to-end frontend tests, SQL Server, and a richer review workflow (reject/comments).
