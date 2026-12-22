# Add and edit shoes

**Frontend approved with adjustments. Paused for backend compatibility review.** Limit changes to the active rotation in StrideKit.Web. Keep the API, domain, database and lifecycle operations unchanged. No upload service, new routes, state library or runtime dependencies.

## 1. Resolve compatibility before enabling writes

Commit bd69ceb inserted three implicit enum members after TempoRun. The current numeric API matches shoeTypes.ts. Historical numeric values are **incompatible** except for zero.

| Value | Before | Current |
| --- | --- | --- |
| 0 | TempoRun | TempoRun |
| 1 | LongRun | Speed |
| 2 | EasyRun | Raceday |
| 3 | RecoveryRun | Workout |
| 4, 5, 6 | Unassigned | LongRun, EasyRun, RecoveryRun respectively |

**Verified December 22, 2026.** In a fresh SQL Server LocalDB database, the API at 529b088 saved [0,1,2,3] as numeric JSON. With the current enum, GET and PUT returned those same numbers and SQL retained them. A new fixture persisted [4,5,6]. Workout exists at 3. The old RecoveryRun now reads as Workout. Only fixtures were used and the test database was removed.

### Backend compatibility proposal requiring approval

Pin the current column of the table above as explicit C# assignments to protect current API clients. Mirror those exact names and numbers in a TypeScript RunType constant object with a derived value type, keeping display labels separate. Do not translate in the browser. Add regression tests for numeric identities and JSON persistence.

First establish whether any pre-expansion records exist through an authorized read-only audit and reliable history or backups. If none exist, no data change is needed. For confirmed legacy values only, separately review a backed-up, transactional conversion of 1 to 4, 2 to 5 and 3 to 6 with a dry run and rollback verification. Leave ambiguous records untouched for owner review. Creation dates alone cannot establish whether values were later edited. Never apply a blanket conversion. Restoring the old numbering instead would break current clients and require equivalent reconciliation of newer records. Explicit assignments alone cannot repair old data.

### Separate purchase date proposal requiring approval

The frontend will allow blank or 1990-01-01 through 3000-12-31 inclusive. Existing out-of-range dates should be displayed and flagged without silent correction. Recommend one shared domain rule for nullable DateOnly values enforced on assignment and reused in both request validators to return PurchaseDate field errors. Test null, both endpoints and one day outside each for POST and PUT. Check existing data before enforcement to avoid breaking reads or unrelated edits. Frontend-only validation leaves direct API callers unrestricted. No backend changes approved yet.

## 2. Define contracts and writes

Keep files under src/features/shoes. Retain ShoeResponse in shoeTypes.ts and add CreateShoeRequest and UpdateShoeRequest interfaces sharing the same editable fields through a private base. Separate named contracts keep future changes local. Duplicating the fields invites drift. Move activeStatus and runTypeLabels to shoeConstants.ts and update ShoeCard and ShoesPage imports. Derive checkbox options from the same mapping using numeric keys. Keeping everything together saves one file but mixes runtime values with transport types.

In shoesApi.ts add createShoe(request, signal) and updateShoe(id, request, signal). Share a small JSON write helper for POST /api/shoes (201) and PUT /api/shoes/{id} (200). Pass AbortSignal to fetch and return the full ShoeResponse. Keep GET and its retry path intact. Send every editable field on PUT because ShoeService replaces them. Exclude id, status, archive flags and lifecycle timestamps.

| Request field | Form behavior and validation |
| --- | --- |
| brand, model | Required, reject whitespace-only, at most 100 characters each |
| nickName, colorway | Nullable text, at most 100 each. Read **nickname** from the response and send **nickName** from request DTO NickName |
| purchaseDate | Nullable valid YYYY-MM-DD, 1990-01-01 through 3000-12-31 inclusive, no timezone conversion or past-only restriction |
| startingMileage | Default 0 on Add. Require a finite number ≥ 0, allow decimals |
| suggestedReplacementMileage | Blank means null, otherwise finite and > 0. No cross-field mileage rule |
| image | Nullable text source, retain existing image fallback. Keep the Image property and placeholder. Defer uploads, storage and Google Drive until after MVP |
| notes | Nullable multiline text up to 2,000 characters |
| runTypes | Always send an array of defined numeric values. Empty is valid. Block unknown values with an explanation instead of silently dropping them |

Keep input strings in the draft until submission so blank and zero remain distinct. Map cleared optional fields to null. Initialize once per opening from a fresh draft or a copy of the selected response, including its run types. Use small pure mapping and validation functions in shoeForm.ts. Client checks provide immediate feedback. The server remains authoritative.

## 3. Integrate one modal and one save path

- ShoesPage already owns rotation, selectedId, panel focus and rail scrolling. Keep a single closed/add/edit state with the captured edit target. Keep Add Shoe beside the rotation heading for both populated and empty results by removing the empty early return. Show Edit Shoe for the featured pair only, outside rail buttons. Wait for GET success before offering writes to avoid load races.
- Mount ShoeForm.tsx per opening. It owns draft, errors and pending state and calls one async save callback. ShoesPage chooses the API operation and reconciles success. Prefer native dialog with showModal() over a custom overlay for background inertness and keyboard containment. Clean up on unmount and tolerate React Strict Mode.
- Use docs/design/StrideKit-Rotation.html as primary visual reference when restored. It was absent during inspection. Compare before visual sign-off. Follow index.css Inter, night, lime, line, muted, card radius, gutter and desktop tokens. Use a dark surface, lime primary action and visible focus rings. Stack fields on narrow screens, pair related fields on desktop, constrain height to the viewport and allow scrolling to all controls.
- Label the dialog by its heading. Use explicit labels, a run type fieldset and legend, linked errors and aria-invalid. Focus brand on open, first invalid field or an announced error summary on failure. Test Tab and Shift+Tab containment. Cancel, close and Escape discard only the draft and restore trigger focus.
- Guard submit synchronously against repeated clicks and Enter. While saving, disable inputs, submission and dismissal including native Escape, announce progress and abort on unmount. Release the guard on settlement. Cancellation before save does no I/O. An aborted write can still commit.
- Parse validation problem errors including PascalCase, camelCase and JSON paths such as $.runTypes[0]. Show unmapped errors at form level. Handle domain errors, missing or archived shoes, network failures, invalid responses and 5xx with safe messages. Preserve inputs and selection on failure. Allow correction and resubmission. For uncertain outcomes advise checking the rotation before retrying, especially POST. Never retry automatically.
- On success use the returned shoe, upsert by id without duplicates, preserve edit position, append new shoes and reapply active/non-archived filtering. Select the saved id if visible, otherwise fall back to first or empty. Derive count and rail from rotation. This avoids a second GET and its failure path but will not refresh unrelated concurrent changes. Close before focusing the featured panel. Account for unchanged selectedId on Edit, where the existing effect will not rerun. Announce success and focus Add if empty.

## 4. Verify incrementally

No frontend test runner is configured. Recommend **Vitest, jsdom, @testing-library/react and @testing-library/user-event** as development dependencies with a test script, subject to approval. Use stubbed fetch and a minimal dialog shim only if required. Node's built-in runner reduces dependencies for pure functions and HTTP tests but leaves the React interactions to manual checks.

1. Test request mapping, null clearing, casing, date round trips, fractional and invalid numbers, length boundaries, whitespace, empty and unknown run types. Assert method, route, signal, JSON body, success parsing and problem mapping.
2. Render ShoesPage with fixture GET responses. Exercise first Add, Add to populated rotation, Edit after rail selection, unchanged-id Edit, cancel/reopen, failed validation then retry, delayed double submit, unmount, missing record and malformed/network failures. Verify exact write counts, retained values, server-normalized details, count, selection and focus.
3. Run the approved tests, npm run lint and npm run build from StrideKit.Web.
4. Use Codex Computer Use where available against a dedicated local API. Confirm the Vite proxy target and disposable database identity before writes. Stop browser writes if isolation cannot be verified. Start empty, create two uniquely prefixed test pairs, switch and edit only those ids, clear optional fields, reload and confirm persistence. Check cancel, keyboard navigation, focus restoration, errors and recovery with controlled failures, mobile scrolling and desktop layout against the prototype. Record results and dispose only of the test environment. Never target personal records.

Approval covers the proposed file split, native modal and pending behavior, local reconciliation, and test tooling choice. Any backend remediation requires separate review.
