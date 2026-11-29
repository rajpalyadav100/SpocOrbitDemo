---
name: add-cqrs-command
description: Add a MediatR command (state-changing operation) following this repo's Request/Handler/Validator folder pattern. Use when the current story needs a new write operation.
---

# Add CQRS Command

Scope: only the command required by the current story. Reference: `SpocOrbit.Platform.Application/Commands/CreateWebsite/`.

## Steps
1. Create folder `Application/Commands/<VerbNoun>/` with:
   - `<VerbNoun>Request.cs`: `IRequest<ApiResponse<TPayload>>` class with settable properties (route id + body fields). Never include organization id.
   - `<VerbNoun>Handler.cs`: inject `IServiceContainer` and `ICurrentUser`; call `_serviceContainer.<X>Service.<Method>(_currentUser.OrganizationId, ...)`; return `ApiResponse<T>.Ok(...)`. Handlers stay thin (no SQL, no business rules).
   - `<VerbNoun>RequestValidator.cs`: FluentValidation `AbstractValidator<Request>` for shape checks (required, length, format). Auto-registered by assembly scan; `ValidationBehaviour` turns failures into 422.
2. If the service method does not exist, use `add-service-method`.
3. Expose it with `add-api-endpoint`.
4. Plan-limited creation: the service must call `EnsureWithinLimitAsync` then `RecordUsageAsync`.

## Checklist
- Naming `<Verb><Noun>Request|Handler|RequestValidator`, ticket ID in the summary comment.
- No registration needed for MediatR/validators (scanned); service registration only if a new service was added.
- Errors thrown as Domain exceptions, not returned as codes.
