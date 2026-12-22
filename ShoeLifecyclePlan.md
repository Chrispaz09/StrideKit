# Shoe lifecycle workflows

Proposed for review. Start with Retire and Reactivate. Review that increment before adding Archive and Restore. Keep the existing API, domain rules, database and dependencies.

## Behavior

ShoeStatus has two numeric API values, Active (0) and Retired (1). Archiving is independent of status. The domain owns timestamps and rejects editing, retiring or reactivating archived shoes. A retired shoe can still be edited.

| Featured pair | Available actions after both increments | Result |
| --- | --- | --- |
| Active | Edit, Retire, Archive | Retire sets the retirement date. Archive preserves active status. |
| Retired | Edit, Reactivate, Archive | Reactivate clears the retirement date. Archive preserves retirement. |
| Archived | Restore | Restore clears the archive date and returns the pair to its previous status. |

## 1. Retire and Reactivate

- In ShoesPage, keep the complete non-archived collection returned by GET /api/shoes?archived=false. Derive Active and Retired views, counts, featured pair and rail from it. Filter only the display, including after Add or Edit. Default to Active and keep both views reachable when empty.
- Use compact, labeled filter buttons with aria-pressed and the existing Tailwind theme. Reuse ShoeCard. Keep actions on the featured pair, outside rail buttons. Add shoe creates an active pair and selects it in Active. Editing keeps the current view and selection.
- Recommend a native confirmation dialog naming the shoe and the effect of each transition. Reactivating clears the original retirement date. A one-click action is faster but makes accidental changes easier. Focus Cancel initially, support Escape before submission and return focus on cancel. Keep ShoeForm dedicated to editing fields.
- After a successful move, keep the current view and feature the next available pair, falling back to the previous one. Announce the destination and focus the featured panel or the current filter if empty. Automatically following the moved pair would make it easier to inspect but interrupt reviewing several shoes in a row.

## 2. Archive and Restore

- Load archived and non-archived shoes in parallel on startup. Derive all three counts from those collections. Reuse the lists on filter changes and reconcile the saved shoe by id after writes. Never treat a failed load as an empty list.
- Offer Archive on both non-archived views. Explain that the pair remains recoverable. In Archived show its prior status and Restore only. Refresh the destination collection before displaying it. Do not automatically reactivate a restored retired shoe.

## Integration and failure handling

- Keep status values in shoeConstants.ts, HTTP behavior in shoesApi.ts and view coordination in ShoesPage.tsx. Use a small ShoeLifecycleDialog.tsx for the shared confirmation. Stay within features/shoes. No new routes or state library.
- Send a bodyless PATCH /api/shoes/{id}/{action} with an AbortSignal. Limit action to retire, reactivate, archive or restore as each increment ships. Expect 204 No Content. Never parse a response body on success or automatically retry a write.
- Recommend GET /api/shoes/{id} after success to reconcile the saved shoe by id, including server timestamps. This costs one additional read but avoids guessing dates or reloading the whole list. If that read fails after 204, report the successful change and offer a list refresh without resending PATCH. Prevent further writes against stale data.
- Guard duplicate confirmation and disable conflicting actions while pending. Abort on unmount. For a missing shoe, archive conflict or uncertain network outcome, explain the issue and refresh before retrying. Preserve the selection when a rejected action leaves the shoe in place.

## Verification

- Use Vitest and Testing Library to cover filtering, counts, empty views, Add and Edit regressions, confirmation and cancellation, keyboard focus, request path and method, duplicate prevention, 204 reconciliation, failed refresh, stale responses and recovery.
- In increment two test both Active and Retired through archive and restore, including preserved retirement date and unavailable actions. Run frontend tests, lint, production build and existing backend lifecycle tests.
- Use Codex Computer Use against a verified disposable database with synthetic pairs only. Exercise transitions, reload, last-pair removal, keyboard navigation and narrow layouts. Leave personal records untouched. Use the separate prototype only for visual comparison.
