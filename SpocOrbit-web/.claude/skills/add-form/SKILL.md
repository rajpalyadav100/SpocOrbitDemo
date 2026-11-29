---
name: add-form
description: Add a form (create/edit/settings/auth) to spoc-orbit-web using the repo's pattern — local useState, local validate(), Field component, Alert errors, thunk unwrap submit, in-place edit mode.
---

# add-form

Reference: `features/websites/WebsitesPage.tsx` (create + in-place edit), `features/auth/LoginPage.tsx`, `RegisterPage.tsx` (values object + `set(key)`), `features/monitoring/NotificationSettingsPage.tsx` (toggles + Save).

## Steps
1. State: one `useState` per field, or a `values` object with a `set(key)` curry (`RegisterPage`). Add `errors: Errors` (type from `features/auth/validation.ts`), `formError`, and a `submitting`/status flag.
2. Validation: write a local `validate(): Errors` returning `{ field: 'message' }`; reuse `isEmail`/`isValid` from `features/auth/validation.ts`. Validate on submit only (repo behaviour). Feature-specific rules stay local (e.g. `validateUrl`: HTTPS-only; password min 8).
3. Markup: `<form noValidate onSubmit={handleSubmit}>`; `e.preventDefault()`; `Field` for text-like inputs (`name`, `label`, `type`, `value`, `onChange`, `error`, `hint`). `Field` sets `id=name`, `aria-invalid`, `aria-describedby="${name}-error"`.
4. Non-text inputs (select, checkbox, textarea) are hand-written — copy `MembersPage` (role select, `so-field--inline`) or `NotificationSettingsPage` (`so-toggle-row`). Give each its own `<label>`/`htmlFor`.
5. Submit: `setErrors(found); if (!isValid(found)) return;` then `try { await dispatch(thunk(args)).unwrap(); reset } catch (e) { setFormError(typeof e === 'string' ? e : 'fallback message') }`. For page-local APIs, call the `api/*Api.ts` function and use `toErrorMessage(e)`.
6. Feedback: `<Alert variant="error">{formError}</Alert>` / `success`; button `disabled` while pending with label like "Saving…"; optional "Saved!" flip (2.5 s) as in `NotificationSettingsPage`.
7. Edit mode: keep an `editing` item in state; load it into the same form, change title/button text ("Edit …" / "Save changes"), add Cancel (see `WebsitesPage`).
8. Backend errors: 422 messages arrive flattened into one string — show them in the form-level Alert; 402 (plan limit) message likewise.

## Pitfalls
- Unique `name` per `Field` on a page (id collision).
- `Field` has no select/textarea/checkbox support.
- No form library, no blur validation, no field-level server error mapping exists.
- No confirm dialog/modal exists for destructive actions.
