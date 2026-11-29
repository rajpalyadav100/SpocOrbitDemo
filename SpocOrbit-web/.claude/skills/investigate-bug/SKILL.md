---
name: investigate-bug
description: Investigate a reported defect in spoc-orbit-web — reproduce, trace only the directly related code path (page → slice/api → client interceptors → backend contract), identify root cause, and report; no unrelated changes.
---

# investigate-bug

## Scope
Only the reported defect and directly related code paths. Record unrelated problems as notes; do not fix them.

## Steps
1. Restate symptom, expected vs actual, where (route/page), and any error text/status code. Ask for missing repro details.
2. Locate the entry point: route in `routes/AppRoutes.tsx` → page in `features/<name>/` → data source (slice thunk or page-local `useEffect`) → `api/<domain>Api.ts` → `api/client.ts` interceptors.
3. Check the usual suspects from this repo:
   - **Contract drift**: `types/*` / `api/*Api.ts` vs backend controller/request models (hand-copied; e.g. FIX-002 breaking change — PATCH to `Resolved` now 409 `FIX.VERIFICATION_REQUIRED`).
   - **Auth/session**: 401 refresh single-flight, `NO_REFRESH` list, session-expired event → `useSessionExpiry`; `X-Organization-Id` from `activeOrganizationId`; 403 emits `dg:forbidden` with no listener (silent).
   - **Status/error handling**: errors flattened by `toErrorMessage`; server field errors not mapped to fields; status `idle/loading/ready/error` transitions in the slice.
   - **Effects**: missing deps, `exhaustive-deps` disabled inline, no AbortController (stale responses), `useDebounced` timing.
   - **Forms**: duplicate `Field` names (id collision), validation only on submit.
   - **UI state**: `expanded`/`editing`/panel state not reset; sidebar drawer closes on pathname change only.
   - **Backend**: 402/412/428/422 semantics, tenant scoping returning 404 for other orgs, pagination caps, plan limits.
4. Reproduce with the smallest check available (read code, run `npm test`, run `npm run dev` with the API if possible). State clearly if you could not run something.
5. Identify root cause with file:line evidence. Distinguish cause from symptom.
6. Propose the minimal fix scoped to that path, and the test that would catch it (`create-tests`). Apply the fix only if asked.

## Output
Symptom · reproduction status · root cause (file:line) · minimal fix · test · related notes (out of scope).
