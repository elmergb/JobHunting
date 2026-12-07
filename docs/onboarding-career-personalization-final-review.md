# Phase 4.8 — Onboarding and Career Personalization Final Review

Reviewed: 2026-12-07. Scope: registration, career preference persistence and APIs, suggestions, onboarding, Settings, and Jooble-backed Job Board discovery.

## Overall status

The source-level integration is coherent and builds. **Formal end-to-end closure is pending.** The database integration tests and authenticated browser journeys could not be completed in this environment. No live Jooble request was made during this review.

## Architecture and data flow

1. `UserService.CreateAsync` inserts `User` and a `Pending` `UserCareerPreference` in one Unit of Work transaction. `AddUserCareerPreferences` backfills existing users as `Skipped` and adds a unique `UserId` index.
2. `CareerPreferencesController` requires authentication. `CareerPreferenceService.LoadAsync` obtains the user ID from `ICurrentUserService`; the repository query is scoped to that ID. The client cannot supply a user ID or status. `UpdateAsync` changes answers without changing onboarding status. `CompleteAsync` and `SkipAsync` enforce exclusive, repeatable transitions.
3. The frontend uses user-keyed React Query preference state. The auth provider clears that cache on login, logout, and expiration. `OnboardingRoute` waits for the preference response, redirects `Pending` users, and allows a workspace bypass if status retrieval fails.
4. Onboarding and Settings use the same preference API and tag selection helper. Settings refetches before a full-replacement PUT, merges the edited field with the latest other fields, and detects a changed edited field. The successful response updates the shared query cache.
5. Onboarding, Settings, and Job Board reuse `GET /api/career-suggestions`. Suggestions are derived from the backend catalog, with no Jooble call. The Job Board uses a mutation to call `POST /api/job-postings/external/search` only on Search, Browse all, pagination, or Retry. Switching discovery modes and preference updates do not invoke that mutation.
6. The backend validates the external search, chooses one role using `roleIndex`, and makes one provider request. The authenticated endpoint has a five-per-minute rate policy; `JoobleRequestBudget` also limits one process to 100 attempted requests per UTC day. Provider data is not persisted. Missing salary, company, location, type, and publication information are presented as unavailable rather than invented.

## Journey verification

| Journey | Evidence obtained | Still needed |
| --- | --- | --- |
| New registration → first login → complete → For You | Transaction, status, route, and mapping code traced; domain/service and frontend tests pass | Authenticated HTTP/browser run with database persistence and one deliberate Jooble search |
| New registration → skip → Explore All | Skip transition and general search mapping tested | Authenticated browser run |
| Existing user login | Migration backfill inspected; route handles `Skipped` | Database migration integration test and login after backfill |
| Partial or empty answers | Domain permits empty collections; completion payload and route inspected | Browser form submission and reload |
| Settings update → Job Board | PUT merge and query cache behavior reviewed; pure tests cover unrelated-field preservation | Authenticated GET/PUT/reload and navigation test |
| Explore All outside preferences | Independent draft and request mapping tested | Browser request/response comparison |
| Logout, login, reload, account switch | Auth cache clearing, user-keyed queries, and token tests reviewed; Settings save checks auth generation after refetch | Multi-account browser run, including multiple tabs |
| Expiration and API failures | 401 handling, retry/error UI, and auth interceptor reviewed | Browser network failure and revoked-session run |

Three unauthenticated HTTP requests to the running local server returned **401** for career preferences, career suggestions, and external search. No authenticated response or database row was inspected.

## Findings and fixes

| Severity | Finding | Action |
| --- | --- | --- |
| Low, fixed | Onboarding course and Job Board search text checked length but did not reject control characters that the backend rejects. | Added shared control-character validation and a focused test. |
| Medium, mitigated | A Settings save could continue after account/session change during its preflight GET. | Compare auth generation before PUT and stop with a clear message if it changed. |
| Medium, open | The preference PUT replaces the entire record and has no version/ETag. The Settings GET-then-merge approach preserves fields known at preflight time, but cannot prevent a concurrent write between GET and PUT. | Requires an API concurrency contract for full protection; no schema/API change was made in this review. |
| Verification blocker | The configured SQL Server service is stopped; isolated integration tests failed during connection setup. LocalDB also failed to start an automatic instance. | Restore a usable isolated SQL Server test environment and rerun the four SQL integration tests. |
| Existing unrelated gate | The auth-session timestamp test creates a session on 2026-12-05 that expires one day later. The active-session query correctly excludes it on this review date, so `Assert.Single()` fails. Full frontend lint also reports 12 errors in shared UI/hooks. | Refresh the test fixture and address lint separately before declaring the entire repository green. |
| Low, concurrent workspace change | Three backend files gained formatting-only edits during this review. The root `git diff --check` reports trailing whitespace in `UserCareerPreference.cs`. | Preserve the other editor's changes and clean those lines separately. |

Phase 4.8 changes made by this review: [OnboardingPage](../frontend/src/pages/OnboardingPage.tsx), [SearchForm](../frontend/src/features/jobBoard/components/SearchForm.tsx), [JobPreferences](../frontend/src/features/settings/components/JobPreferences.tsx), and [career selection test](../frontend/tests/careerSelection.test.mjs). The first two now reject backend-invalid control characters before submitting; Settings stops a save when the auth generation changes during its preflight fetch. Earlier uncommitted frontend work in this workspace was preserved. No backend code, schema, or migration was changed by this review.

Primary source references: [career preference entity](../JobHunting.Domain/Entities/UserCareerPreference.cs), [migration](../JobHunting.Infrastructure/Migrations/20261206153155_AddUserCareerPreferences.cs), [registration service](../JobHunting.Application/Services/Service/UserService.cs), [preference service](../JobHunting.Application/Services/Service/CareerPreferenceService.cs), [preference controller](../JobHunting/Controllers/CareerPreferencesController.cs), [suggestion service](../JobHunting.Application/Services/Service/CareerSuggestionService.cs), [onboarding route](../frontend/src/features/onboarding/components/OnboardingRoute.tsx), [personalized Job Board](../frontend/src/pages/JobBoardPage.tsx), and [Jooble provider](../JobHunting.Infrastructure/ExternalJobs/JoobleJobProvider.cs).

## Verification results

- `dotnet build JobHunting.slnx --no-restore`: **passed** on the final workspace state with 28 warnings, including dependency advisories and nullable-reference warnings.
- Full backend tests without SQL test environment: **64 passed, 1 failed, 4 skipped** (69 total). `AuthSessionManagementTests.SessionResponseMarksSqlServerClockValuesAsUtc` uses a fixed 2026-12-05 sign-in and a one-day lifetime; the session is expired on the review date and the test's `Assert.Single()` fails. Excluding that unrelated test: **64 passed, 4 skipped**.
- Focused career preference, suggestion, and external search tests: **19 passed, 2 skipped** (21 total). The skipped tests require SQL Server.
- Attempted the two career preference SQL tests with an isolated database template derived from local configuration: both failed before assertions because the SQL Server connection was unavailable. Attempted LocalDB: both failed before assertions because the automatic instance could not start. These are failed test executions, not passing database verification.
- Frontend tests: **15 passed**. TypeScript check and Vite production build: **passed**. Changed-file ESLint and frontend `git diff --check`: **passed**. Root `git diff --check` fails on concurrent backend formatting edits.
- Full frontend ESLint: **failed with 12 errors** in existing shared UI and `useMobile` files, outside this feature.
- Live Jooble requests during review: **0**. The code path and existing backend tests support deliberate, single-request searches; browser Network verification was unavailable.

## Technical debt and provider limits

- `JoobleRequestBudget` is process-local and resets on restart; distributed instances need shared quota coordination.
- External search accepts one industry and one location per request. Saved alternatives are selectable, not searched together.
- Jooble cannot reliably enforce detailed employment type, experience, or work arrangement preferences. The UI describes these as context and discloses that opportunity type is not an exact provider filter.
- The suggestion hook currently lives under `jobBoard` although onboarding and Settings reuse it. The mapping itself remains centralized in the backend.
- Frontend automated coverage emphasizes mapping/utilities and token behavior. There is no authenticated component/browser end-to-end suite.
- The solution build reports package advisories for `System.Security.Cryptography.Pkcs` 9.0.11 and `Microsoft.OpenApi` 2.0.0, including high-severity notices. Review upgrades in the separate dependency maintenance work.

## Manual closure checklist

1. Restore an isolated SQL Server test connection, set `JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE` with `{database}` as the database placeholder, and rerun the backend suite. Confirm migration backfill, atomic registration rollback, ownership, and persistence tests pass.
2. With disposable local test accounts, verify all eight journeys above in browser Network and database records. Use one completed, one skipped, and one existing backfilled account. Confirm account A's preferences never appear for account B.
3. Confirm no `POST /api/job-postings/external/search` occurs during login, onboarding, Settings saves, Job Board mount, or mode switching. Make one deliberate search and inspect its JWT-authenticated request/response, role index, location, pagination, and error states. Avoid repeated live Jooble calls.
4. Check desktop and narrow mobile layouts, keyboard access, loading/error states, and the unaffected Applications, Calendar, and other Settings pages.
5. Resolve or explicitly waive the existing full-suite auth-session failure, full lint errors, and dependency advisories according to the repository's release gate.

**Recommendation:** Keep the module open for final sign-off until the isolated database tests and authenticated browser journeys pass. No source-level blocker was found in the reviewed personalization flow after the fixes above, but the unexecuted checks are material.
