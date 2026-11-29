---
name: add-service-method
description: Add application-service logic and Dapper repository access following this repo's ports/adapters pattern, including tenant filtering and entitlement checks. Use when a story needs new business logic or data access.
---

# Add Service Method (+ repository)

Scope: only what the current story needs. References: `Application/Services/WebsiteService.cs`, `Ports/In/IWebsiteService.cs`, `Ports/Out/IWebsiteRepository`, `Infrastructure/Repositories/WebsiteRepository.cs`.

## Steps
1. Port: add the method to `Application/Ports/In/I<X>Service.cs` (new service: also add a property to `IServiceContainer` and constructor/property in `Containers/ServiceContainer.cs`).
2. Implement in `Application/Services/<X>Service.cs`. First parameter is `organizationId` for tenant data. Business rules and input normalization live here; throw Domain exceptions (`ValidationException` with field dictionary, `NotFoundException`, `ConflictException`, `ForbiddenException`).
3. Entitlements: for plan-limited creation call `IEntitlementService.EnsureWithinLimitAsync` before and `RecordUsageAsync` after; record a compensating event on archive/delete. Use `Domain/Constants/FeatureCodes`.
4. Repository port: add to `Application/Ports/Out/I<X>Repository.cs`; row models in `Application/Models/<Area>` (`*Row`).
5. Implement in `Infrastructure/Repositories/<X>Repository.cs` using `DapperDataAccess`, raw-string SQL, parameters only, snake_case columns, `WHERE organization_id = @organizationId AND ...`.
6. DI: register new service/repository (scoped) in `Infrastructure/BuilderExtensions.cs`, next to the existing ones.
7. Schema needed? Use `add-db-migration`.
8. Tests: see `create-tests` (fake repositories).

## Checklist
- Every SQL statement on tenant data filters `organization_id`; cross-tenant lookups yield not-found.
- No concatenated SQL; no secrets in logs.
- Operations needing atomicity: note that no unit-of-work exists; prefer a single SQL statement (e.g. `MERGE ... WITH (HOLDLOCK)`).
