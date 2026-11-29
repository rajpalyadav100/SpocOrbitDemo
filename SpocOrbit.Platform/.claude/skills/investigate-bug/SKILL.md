---
name: investigate-bug
description: Investigate a reported defect by tracing only the directly related code path through this repo's layers. Use when given a bug report.
---

# Investigate Bug (defect scope)

Scope: the reported symptom and the code paths it touches. Do not audit unrelated code; mention other issues only if they are part of the cause.

## Steps
1. Capture symptom, expected vs actual, endpoint/page, org/user context, and any status code/correlation id (`X-Correlation-Id`).
2. Trace the path in order, stopping at the first fault:
   - Frontend (if UI): page -> slice thunk -> `api/<x>Api.ts` -> `api/client.ts` interceptors (401 refresh, org header).
   - `Controllers/v1/<X>Controller` -> request object -> `ValidationBehaviour` (422) -> handler -> service -> repository SQL.
   - Cross-cutting causes seen in this repo: `ExceptionMiddleware` status mapping; entitlement 402; missing `organization_id` filter; JWT/cookie expiry or stale role claim; website not verified; crawl state-machine transition 409; worker `Enabled` flag; render mode/Playwright disabled; config/appsettings values; migration not applied.
3. Reproduce with the smallest case (a failing unit test with a fake, or a request sequence). Confirm the root cause with evidence (code line, query, config).
4. Report: root cause, evidence (file:line), minimal fix proposal, regression test to add, and any Breaking Change Check impact. Apply the fix only if asked; keep it minimal and add the regression test (`create-tests`).
