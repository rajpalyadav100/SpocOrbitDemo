# GAP-03: Require OrgMember on crawl write endpoints

## Change
`WebApi/Controllers/v1/CrawlController.cs` now requires `[Authorize(Policy = "OrgMember")]` (Owner, Admin, Member) on:

| Method | Route (`/api/v1/websites/{websiteId}/crawl/...`) |
|---|---|
| PUT | `configurations` |
| PUT | `configurations/{configurationId}` |
| POST | `jobs` |
| POST | `jobs/{jobId}/cancel` |
| PUT | `schedule` |

The GET routes (`status`, `jobs`, `jobs/{jobId}`, `configurations`) still need only a signed-in user.
`AuditSchedulesController` already required OrgMember on create, update, status and archive, so its code is unchanged. The tests now lock it in.

## "Viewer"
There is no Viewer role: `OrganizationRole` is Member/Admin/Owner. In this story, "viewer" means a signed-in caller whose token has none of those role claims. The policy rejects that caller with 403. Members, Admins and Owners are unaffected.

## Contracts
- Routes, request/response bodies, DTOs and enums are unchanged. There is no migration and no frontend change.
- Behaviour change: a caller without a valid org role now gets 403 instead of 200/202.
- A policy 403 comes from the authorization middleware with an empty body, not the `ApiResponse` envelope. That is the same as every other OrgMember route.

## Tests
- `Tests/WebApi/ControllerAuthorizationTests.cs`:
  - each of the 9 write actions carries OrgMember
  - the 8 read actions carry no role policy
- `Tests/WebApi/CrawlWriteAuthorizationLiveTests.cs` (`[SqlServerFact]`, runs when `SPOCORBIT_TEST_SQLSERVER` is set):
  - a viewer gets 403 on all 9 write routes
  - a viewer gets 200 on the 4 crawl GETs
  - a Member can still set the schedule
  - a Member is not rejected (no 401/403) on any of the 5 crawl write routes

## Accepted risks / noted, not fixed
- Defense in depth: sign-in never issues a token without a role, so today the 403 mainly covers role-less or hand-made tokens. The policy checks the role claim in the token, not DB membership. A removed member's still-valid access token still carries `Member` and passes until it expires. Revoking access immediately would need a membership check or token revocation (out of scope). A future Viewer role must stay outside OrgMember.
- Callers from another organization get 404, not 403: the tenant comes from the JWT and repositories filter `organization_id`.
- `CancelJob` does not pass `websiteId` to `CancelCrawlJobRequest` (pre-existing; the handler still filters by organization).
- From AUTH-002: whether `SetCrawlScheduleRequest` should also require a verified email is still open.
