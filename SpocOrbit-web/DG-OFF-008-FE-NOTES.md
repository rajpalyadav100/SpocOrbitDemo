# DG-OFF-008 / FE-OFF-008 — AI Outreach and Prospect CRM (frontend notes)

## Status: phase 1
Working screens (backed by BE-OFF-008, see `../SpocOrbit.Platform/DG-OFF-008-BE-NOTES.md`): CRM dashboard, prospect list, add/edit prospect, prospect profile (Overview), suppression list + add.
`types/outreach.ts` and `api/outreachApi.ts` match the real backend: `GET outreach/dashboard`, `GET|POST prospects`, `GET|PUT prospects/{id}`, `GET|POST suppression-list`.

## Tabs
All seven design tabs are shown: Overview, Prospects, Outreach, Follow-ups, Activities, Suppression List, Settings.
Outreach, Follow-ups, Activities and Settings open `NotAvailablePage`, which names the missing backend piece and shows no data or working-looking controls.
(The story says to hide undelivered tabs; they are shown on request. To hide them, filter `TABS` on `ready` in `OutreachShell.tsx` and remove their routes.)

## Capabilities
The backend returns `capabilities: []` until the SPA serves its routes. The shell therefore treats `prospects`, `prospect_create`, `prospect_update`, `suppression`, `suppression_add` as delivered (`DELIVERED` in `OutreachShell.tsx`); writes still need `access.canEdit`. Backend should start advertising these.

## Gaps vs the story (backend not available or not built here)
- No date range (dashboard has none), no funnel/trend/integration/sending-limit data (returned as null; cards show empty states).
- No owner names/list, contact info on the list, duplicate pre-check (a duplicate domain is a 409 shown on the form), global activity list.
- Backend has endpoints, FE screens not built yet: contacts, prospect activities/notes, status/priority/assignment/archive, suppress contact, suppression revoke (owner only; protected reasons are never revocable).
- Backend not built: DG-OFF-007 import, AI drafts, approval/send/schedule, replies/classification, follow-ups, settings/integration, campaigns UI.

## Compliance rules applied
Prospect status is the relationship state, never a delivery status; missing values read "Unavailable" (never 0); source opportunity is a prospect source, not a backlink; no revoke control.
