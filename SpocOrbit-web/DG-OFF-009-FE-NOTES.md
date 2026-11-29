# DG-OFF-009 / FE-OFF-009 — AI Content & Linkable Asset Generator (frontend notes)

## Contract
Built against the real BE-OFF-009 (`SpocOrbit.Platform.WebApi/Controllers/v1/OffPageContentController.cs`, `Application/Models/OffPage/ContentModels.cs`, `Domain/OffPage/ContentValues.cs`). Base path: `/v1/websites/{websiteId}/off-page/content`. Types in `src/types/content.ts`, calls in `src/api/contentApi.ts`.

## Placement
"Content & Linkable Assets" is a tab of the Off-Page SEO shell (`OffPageSeoPage.TABS`) with its own shell and routes under `/off-page-seo/content/*`. The sidebar (`navLinks.ts`) is untouched.

## Screens
Dashboard, library (tabs + URL filters/sort/paging), 6-step wizard, AI generation result, editor (3-pane, markdown), sources & fact-check drawer, version history, compare, review queue, review detail + decision, publication readiness + confirmation + failure, export/copy, asset details + activity, templates.

## How the real API shapes the UI
- **No capability lists.** Authorization is by role policy: reads/authoring/review = member, create/metadata/generate/export/publish = Owner/Admin. Admin-only actions use `access.canEdit` from the Off-Page overview; review decisions show only for the assigned reviewer (`review.reviewerUserId === auth.userId`). A 403 is still shown as a message.
- **Generation is synchronous** (returns the saved version, same `Idempotency-Key` = same version). There is no run, queue, progress, cancel or retry, so the "progress" screen is a result screen (`assets/:id/generation/:versionId`). Regenerate-all creates a new version; "rewrite" works on selected text (`selectedText`) because sections have no ids.
- **Content is markdown/plain text only** (no raw HTML: no server sanitizer). The editor is a textarea with a markdown toolbar; preview uses an escaping renderer (`renderMarkdown`).
- **Autosave** = `PUT /draft` with `baseVersionId` + `baseChecksum` (409 → conflict state). It only works while the current version is a draft; saving over any other status, or "Save Version", creates a new version (`POST /versions`).
- **Review**: submit needs a reviewer user id and a version id; decisions are `approve` / `reject` / `request-changes` with `feedback`. The list filters by workflow status (`pending`, `in_progress`, `completed`, `cancelled`) and reviewer; the decision is a column.
- **Sources** are replaced as a whole list; the server stamps checked-by/at. Fact-check is the six fixed items.
- **Export** returns content in the response (markdown or text); download is a browser-built file. Export never publishes.
- **Publication**: confirm (`manual_confirmation`) or mark-failed; `backlinkAcquired` is always false from the API and the UI points to DG-OFF-003.
- **User ids** (owner, author, reviewer, checked-by, activity actor) are resolved to names through the organization members list.

## Not available in BE-OFF-009 (nothing shown as working)
- Dashboard recent-activity feed and reviewer-decision counts (only per-asset activity exists).
- Library filters: strategy, opportunity, language/country, publication status.
- Version review status, source/metadata diff, structured section diff (compare is a line diff of title/body).
- Source verification state "unavailable"; fact-check warnings with a resolve action.
- Export formats DOCX/PDF/HTML, secure share link, CMS publish, evidence file upload (an evidence reference text is sent), bulk actions, inline comments.
- Settings (FE-16): no contract. Templates are read-only server presets.
- Asset metadata edit UI (`PUT /assets/{id}` with `If-Match` exists in `contentApi.updateAsset` but no screen uses it yet).
- Import brief / Generate ideas.
- Prospect linking in the wizard (the API supports `prospectId`; the picker is not built).
- Wizard text with no stored field (audience pain points, editorial instructions, excluded claims, citation rules) is sent to the AI as `instructions` only and is not saved.

## Pre-existing
`OffPageSeoPage.test.tsx` was stale (expected 11 tabs, there were 12); updated to 13 for this tab.
