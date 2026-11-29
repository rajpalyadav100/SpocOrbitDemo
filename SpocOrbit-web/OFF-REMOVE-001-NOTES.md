# OFF-REMOVE-001 — Remove Off-Page SEO (web)

Off-Page SEO is removed from the signed-in app so it can be rebuilt step by step after On-Page SEO. Backend counterpart: `../SpocOrbit.Platform/OFF-REMOVE-001-NOTES.md`.

## Removed
- `src/features/offpage/**` (308 files), 13 API modules + tests (`backlinks`, `backlinkQuality`, `campaigns`, `competitor`, `content`, `discovery`,
  `growthManager`, `monitoring`, `offPage`, `offPageStrategy`, `opportunities`, `outreach`, `roi`), their 13 `types/*` files and barrel exports,
  `styles/{campaigns,crm,roi}`.
- Every `/off-page-seo/*` route (incl. the release gate) and its page titles; the Off-Page SEO nav item and the "AI & Automation" nav group.
- Dashboard: Campaign Performance widget, "Discover Backlinks"/"Create Campaign" quick actions, Off-Page/Campaigns/ROI/Alerts module tiles.
  The middle dashboard row is now two columns (`layout.scss`).
- `offpage_seo` in billing labels/order/icons; `VITE_OFFPAGE_ENABLED` (`.env.example`, `vite-env.d.ts`).
- Links into removed screens: homepage feature cards now point to the public `/features/...` pages; Integrations → Google Analytics goes to Contact.

## Kept on purpose (public marketing content, no backend dependency — remove separately if wanted)
`/features/off-page-seo` and `/features/ai-growth-manager` pages, the public nav/sitemap entries for them, blog/help "Off-Page SEO" categories,
and the "Off-Page SEO (Backlinks)" row in the pricing comparison (it now always shows its fallback values). Old `DG-OFF-*`/`FE-OFF-*` notes are kept as history.
Unused Off-Page CSS blocks inside `layout.scss` are left (dead CSS, no runtime effect).

## Verification
`typecheck` and `build` pass; `lint` 0 errors. `vitest`: 723 passed, 6 failed — all pre-existing and unrelated
(Accessibility ×3, ResetPassword ×1, PricingSection ×1, PricingPage ×1; the pricing two were re-run against the original files and fail the same way).
