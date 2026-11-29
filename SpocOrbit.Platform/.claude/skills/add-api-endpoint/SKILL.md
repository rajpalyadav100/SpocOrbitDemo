---
name: add-api-endpoint
description: Add a versioned controller action in WebApi that dispatches a MediatR request. Use when the current story needs a new HTTP route.
---

# Add API Endpoint

Scope: only routes required by the current story. Reference: `WebApi/Controllers/v1/WebsiteController.cs`, `CrawlController.cs`, `SeoController.cs`.

## Steps
1. Put the action in the existing controller for the resource, or add `Controllers/v1/<Name>Controller.cs` with `[ApiController]`, `[ApiVersion("1.0")]`, `[Route("api/v{version:apiVersion}/<resource>")]`, `[Authorize]`.
2. Inject `IMediator`. Build the request from route + body (+ query/headers such as `Idempotency-Key`), `await _mediator.Send(request, ct)`, return `Ok(response)`; use the status code conventions of sibling actions (e.g. 201 for create).
3. Authorization: plain `[Authorize]` for tenant-scoped resources (tenant filtering is in the data layer); `OrgOwner/OrgAdmin/OrgMember` policies for organization/member management (see `OrganizationController`).
4. Never take organization id from route/body for tenant scoping; the only org route id (`organizations/{id}`) is checked against the token org and returns 403 on mismatch.
5. Do not add worker-only transitions as HTTP endpoints.
6. Frontend: add a matching `devgrowth-web/src/api/<x>Api.ts` function (`add-web-feature`) and keep `types/*` in sync.

## Checklist
- Route under `/api/v1`, nouns plural, kebab or existing sibling style.
- No try/catch in controllers (middleware handles errors).
- Swagger picks it up automatically; add `[ProducesResponseType]` only if siblings do.
