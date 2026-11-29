---
name: analyze-user-story
description: Analyze a user story before implementing it in this repo. Maps the story to existing layers, patterns, tables and contracts, and lists the skills and files needed. Use at the start of any story.
---

# Analyze User Story

Scope: only the current story. Do not propose refactors, upgrades or unrelated cleanup.

## Steps
1. Restate the story as acceptance criteria. Ask only about gaps that change the implementation.
2. Classify the work (can be several):
   - Write operation -> `add-cqrs-command`; read operation -> `add-cqrs-query`
   - New HTTP route -> `add-api-endpoint`
   - New business logic or data access -> `add-service-method`
   - Schema change -> `add-db-migration`
   - Scheduled/background processing -> `add-background-worker`
   - New SEO check -> `add-seo-rule`
   - UI page/state -> `add-web-feature`
3. Find the closest existing feature (e.g. Websites, Crawl, Organization, Seo) and read its Request/Handler/Service/Repository/Controller and the matching `DG-*-NOTES.md`.
4. Check the repo constraints for the story:
   - Tenant data? Org id from `ICurrentUser`; every query filters `organization_id`.
   - Plan limit or usage metering? Entitlement check then record; new feature code needs seed SQL.
   - Outbound fetch? `SsrfGuard`.
   - Needs a verified website? Use `EnsureVerifiedAsync`.
   - Authorization: `[Authorize]` only, or `OrgOwner/OrgAdmin/OrgMember` policy?
5. Run the Breaking Change Check from CLAUDE.md: which API routes, DTOs, interfaces, DB objects, frontend types change?
6. Output a short plan: files to create/modify per layer (in dependency order), migration needed yes/no, tests to add, open questions. Stop for confirmation if there are blocking questions.
