---
name: add-cqrs-query
description: Add a MediatR query (read-only operation) following this repo's Request/Handler/Validator folder pattern. Use when the current story needs a new read operation.
---

# Add CQRS Query

Scope: only the query required by the current story. Reference: `SpocOrbit.Platform.Application/Queries/` (e.g. ListMembers, Ping) and `PingQueryValidator`.

## Steps
1. Create `Application/Queries/<GetNoun|ListNoun>/` with `Request.cs`, `Handler.cs`, and a `RequestValidator.cs` when there are filters or ids to validate.
2. Request: `IRequest<ApiResponse<T>>`; filters (e.g. `status`, `severity`, `includeArchived`) as optional properties. No organization id.
3. Handler: read via `IServiceContainer` service using `_currentUser.OrganizationId`; no state changes.
4. Missing or cross-tenant resources throw `NotFoundException` (404).
5. Expose with `add-api-endpoint`; new service/repo reads via `add-service-method`.

## Checklist
- Repository query filters `organization_id` and uses explicit column lists/`*Row` models.
- Lists have a deterministic `ORDER BY`.
- Return payload shape matches the frontend type that will consume it.
