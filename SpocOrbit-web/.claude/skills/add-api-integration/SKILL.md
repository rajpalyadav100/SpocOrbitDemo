---
name: add-api-integration
description: Add or change a backend API call in spoc-orbit-web — api/<domain>Api.ts function, types/<domain>.ts contract, ApiResponse envelope unwrap, error handling, and the matching test mock pattern.
---

# add-api-integration

Reference: `api/websitesApi.ts`, `api/problemsApi.ts` (+ `problemsApi.test.ts`), `api/client.ts`, `types/common.ts`, `types/website.ts`.

## Steps
1. Confirm the endpoint in `../DevGrowth.Platform/DevGrowth.Platform.WebApi/Controllers/v1/` (route `api/v1/<name>`, request/response models in `Application/Commands|Queries/*`). Contracts are copied by hand — a backend change needs the frontend change in the same story.
2. Types: add/update `src/types/<domain>.ts` and export via `types/index.ts` if the domain is new. Enums arrive as strings; JSON is camelCase.
3. API function in `src/api/<domain>Api.ts` (one file per domain): 
   `const { data } = await api.get<ApiResponse<T>>(url, { params }); return data.payload!;`
   Name by verb: `listX`, `getX`, `createX`, `updateX`, `deleteX`. Use the shared `api` instance only (base URL `VITE_API_BASE_URL || '/api'`, cookies, `X-Organization-Id` and 401 refresh handled by interceptors).
4. Special headers when the backend demands them: `If-Match` (412/428 on fix review marks), `Idempotency-Key` (428 missing / 422 reused on verification requests) — see `fixesApi.ts` / `verificationApi.ts`.
5. Errors: callers use `toErrorMessage(err)`; do not parse errors elsewhere. Know the codes: 402 entitlement (`upgradeRequired, feature, limit, used`), 409 (`FIX.VERIFICATION_REQUIRED`), 422 validation, 429 (`Retry-After`).
6. Consumers: Redux thunk (`add-redux-state`) or page-local `useEffect`.
7. Test (see `create-tests`): `vi.mock('./client', () => ({ api: { get: vi.fn() } }))`, import `api` after the mock, `vi.mocked(api.get).mockReset()` in `beforeEach`, assert URL/params and `payload` unwrap.

## Pitfalls
- Don't create a second axios instance or put tokens in JS.
- Don't skip the `payload` unwrap; success is always HTTP 200 with the envelope.
- `api/authMock.ts` is dead — don't use it.
