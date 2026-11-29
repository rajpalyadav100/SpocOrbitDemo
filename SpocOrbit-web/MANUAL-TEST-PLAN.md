# SpocOrbit Web — Manual Test Plan (Tab-by-Tab)

Complete step-by-step manual test script for the SpocOrbit admin application (public site + signed-in app).
Work top to bottom. Mark each row **P** (pass), **F** (fail), **B** (blocked) or **N/A**, and log every failure in the Defect Log (section 13).

---

## 0. Setup

### 0.1 Environment
| # | Step | Expected |
|---|------|----------|
| 0.1 | Start the backend (`../SpocOrbit.Platform`) on `http://localhost:5080`. | API is reachable. |
| 0.2 | In this folder run `npm install` then `npm run dev`. | Vite serves on `http://localhost:5173`. |
| 0.3 | Open `http://localhost:5173` in Chrome (latest). Open DevTools → Console + Network. | Home page loads, no red console errors. |
| 0.4 | Check `.env` matches `.env.example` (`VITE_API_BASE_URL=/api`; `VITE_PERF_*_ENABLED=false` unless backend supports them). | Note values used in the test report. |

### 0.2 Test data you need
| Item | Value used |
|------|-----------|
| User A — **Owner** (new registration) | ____________ |
| User B — **Admin** in same workspace | ____________ |
| User C — **Member** in same workspace | ____________ |
| A real mailbox (for verify / reset emails) | ____________ |
| Website 1 (HTTPS, you control, small, e.g. 20–100 pages) | ____________ |
| Website 2 (HTTPS, second site) | ____________ |
| A competitor domain | ____________ |
| Plans available: Free / paid (for 402 upgrade tests) | ____________ |

### 0.3 Checks to apply on EVERY page (the "page smoke check")
Do these on every page you open, then only note differences:
1. Page title in the browser tab is correct (from `routeTitles.ts`) and says **SpocOrbit** (no "DevGrowth"/"SpocDev" legacy branding).
2. Header (`PageHeader`) shows the right title, description and breadcrumbs; breadcrumbs links work.
3. **Loading** state shows text/skeleton, then data appears.
4. **Empty** state shows a title + muted help text (not a blank card).
5. **Error** state: stop the backend, reload → friendly error + **Retry** button; restart backend, click Retry → data loads.
6. No console errors; no failed (red) Network calls except deliberate ones.
7. Browser **Back/Forward** keep the correct tab selected; **refresh (F5)** on a deep link stays on the same tab.
8. Phone width (DevTools 375 px): no horizontal page scroll, tables scroll inside their box, sidebar collapses to a menu button.
9. Keyboard: **Tab** reaches every button/link/tab with a visible focus ring; **Enter/Space** activates; **Esc** closes dialogs/drawers.

---

## 1. Public website (signed out)

Header menus: **Product**, **Resources**, **Company**, plus **Login** and **Start free trial / Sign Up**. Footer: Product / Resources / Company / Legal.

| ID | Page / Tab | Steps | Expected | Result |
|----|-----------|-------|----------|--------|
| PUB-01 | Home `/` | Open home. Click every hero/CTA button. | CTAs go to `/register` or `/login`; sections render; logo is SpocOrbit. | |
| PUB-02 | Header – Product menu | Hover/click Product. Open each item. | `/features`, `/features/on-page-seo`, `/features/off-page-seo`, `/features/ai-growth-manager`, `/features/seo-reporting`, `/integrations` all load. | |
| PUB-03 | Header – Resources menu | Open each item. | `/blog`, `/case-studies`, `/help`, `/faqs`, `/resources` load. | |
| PUB-04 | Header – Company menu | Open each item. | `/about`, `/contact`, `/security` load. | |
| PUB-05 | Pricing `/pricing` | Toggle monthly/yearly (if present). Click each plan CTA. | Prices switch; CTA goes to register. | |
| PUB-06 | Contact `/contact` | Submit empty form → errors. Fill valid data → submit. | Field errors shown; success or "not available" message, never a crash. | |
| PUB-07 | Blog `/blog` | Open an article card. Try newsletter sign-up. | Article goes to `/blog/<slug>` placeholder; newsletter shows "isn't available yet" if not wired. | |
| PUB-08 | Case studies `/case-studies` | Open one. | `/case-studies/<slug>` placeholder loads. | |
| PUB-09 | Help center `/help` | Search/open an article. | `/help/articles/<slug>` placeholder loads. | |
| PUB-10 | Security `/security` | Check uptime figure, click "Security overview" video button. | Shows SLA only if `VITE_PUBLIC_UPTIME_SLA` set, else "High availability"; button opens video or `/contact`. | |
| PUB-11 | Legal pages | Open `/privacy-policy`, `/terms`, `/cookie-policy`, `/refund-policy`. Use in-page section links. | Each loads; table of contents scrolls to section; "last updated" date shown. | |
| PUB-12 | Legacy redirects | Open `/privacy`, `/cookies`, `/refund`. | Redirect to `/privacy-policy`, `/cookie-policy`, `/refund-policy`. | |
| PUB-13 | Sitemap `/sitemap` | Click every link. | No link leads to a 404. | |
| PUB-14 | Error pages | Open `/server-error`, `/maintenance`, `/this-does-not-exist`. | Server error page, maintenance page, 404 page with link home. | |
| PUB-15 | Footer | Click every footer link on the home page. | All load; no 404. | |
| PUB-16 | Protected route while signed out | Open `/dashboard` directly. | Redirected to `/login`; after login you return to `/dashboard`. | |

---

## 2. Authentication

### 2.1 Register `/register`
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| REG-01 | Click **Sign Up / Create account** with all fields empty. | "Full name is required.", "Work email is required.", "Password is required." | |
| REG-02 | Full Name = `1234`, Work Email = `abc`. | "Enter a valid full name.", "Enter a valid email address." | |
| REG-03 | Type a weak password. | Password rules checklist shows unmet rules; submit blocked. | |
| REG-04 | Valid Full Name, Work Email, Company (optional), strong Password → submit. | Button shows busy label; redirect to `/verify-email` ("check your inbox"). | |
| REG-05 | Register again with the **same email**. | Server error shown in form-level red alert (no crash). | |
| REG-06 | Click **Sign In** link. | Goes to `/login`. | |

### 2.2 Verify email
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| VER-01 | On `/verify-email`, click **Open inbox** / **Resend**. | Resend shows success + cooldown; repeated clicks rate-limited (429 message). | |
| VER-02 | Open `/verify-email/sent`. | Redirects to `/verify-email`. | |
| VER-03 | Open `/verify-email/resend`, enter email, submit. | Success message; invalid email shows error. | |
| VER-04 | Click the link in the email. | Email verified success page with details and "Go to dashboard". | |
| VER-05 | Click the same link a second time / use an expired link. | Clear "already verified" / "expired" message with resend option. | |

### 2.3 Login `/login`
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| LOG-01 | Submit empty. | "Email is required.", "Password is required." | |
| LOG-02 | Email = `abc`. | "Enter a valid email address." | |
| LOG-03 | Correct email, wrong password. | Form-level error, password not echoed. | |
| LOG-04 | Unverified user logs in. | Message to verify email + resend link. | |
| LOG-05 | Valid login. | Button shows "Signing in…", lands on `/dashboard`. | |
| LOG-06 | Many wrong passwords in a row. | Lockout / 429 "too many attempts" message. | |
| LOG-07 | DevTools → Application → Local Storage. | **No** access/refresh token stored in JS storage (HttpOnly cookies only). Keys use `spocorbit.*` prefix. | |
| LOG-08 | Click **Forgot password?** and **Sign Up Free**. | Go to `/forgot-password` and `/register`. | |

### 2.4 Forgot / Reset password
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| FP-01 | `/forgot-password`: submit empty / invalid email. | Validation errors. | |
| FP-02 | Submit a valid email (also try an unknown email). | Same neutral "if the account exists, we sent a link" message in both cases. | |
| RP-01 | Open reset link from email → `/reset-password?...`. | Reset form with requirements checklist. | |
| RP-02 | Mismatched passwords / weak password. | Errors shown; checklist updates live. | |
| RP-03 | Valid new password → submit. | Success; can log in with new password, old one fails. | |
| RP-04 | Reuse the same reset link. | "Link expired/invalid" message. | |

### 2.5 Session & logout
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| SES-01 | User menu (top-right avatar) → **Log out**. | Back to `/login`; Back button does not show protected data. | |
| SES-02 | Signed in, delete the auth cookies in DevTools, click any nav item. | One refresh attempt, then "session expired" notice and redirect to `/login`. | |
| SES-03 | Leave idle past session lifetime. | Session-expiry warning/redirect works. | |
| SES-04 | Log in in two tabs, log out in one, act in the other. | Second tab ends up on `/login`. | |

---

## 3. App shell (every signed-in page)

| ID | Area | Steps | Expected | Result |
|----|------|-------|----------|--------|
| SH-01 | Sidebar groups | Check groups: **Overview**, **Monitoring**, **AI & Automation**, **Account**. Collapse/expand each. | Groups toggle; active item highlighted. | |
| SH-02 | Sidebar items | Click each: Dashboard, On-Page SEO, Off-Page SEO, Websites, SEO issues, Accessibility, Problems, Fix Center, History, Reports, AI Growth Manager, Workflows, Agent Tasks, Executions, Members, Notifications, Billing, Change password. | Each opens the right page (sections 4–10). | |
| SH-03 | Sidebar badges | Problems / Fix Center badges. | Show New + Regressed count; match Problems page totals. | |
| SH-04 | Global search (navbar) | Click search, type a website name / problem text; press Esc / "Close search". | Results appear; selecting one navigates; Esc closes. | |
| SH-05 | Workspace selector | Open it → list of **Workspaces** → switch workspace. | Data on every page reloads for the selected org (check `X-Organization-Id` header in Network). | |
| SH-06 | Workspace selector → **Create workspace** | Goes to `/organizations/new` (see ACC-01). | | |
| SH-07 | User menu | Items: Edit profile, Change password, Verify email (if unverified), Log out. | Edit profile → `/settings/profile` placeholder; others work. | |
| SH-08 | Mobile | 375 px → "Open navigation" button. | Sidebar slides in; closes after navigation and on Esc. | |
| SH-09 | Rename notice | First login after rename. | One-time SpocOrbit rename notice; dismiss → does not reappear on reload. | |
| SH-10 | Unknown app URL | `/dashboard/xyz`. | 404 page. | |

---

## 4. Dashboard `/dashboard`

| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| DB-01 | Open with **no websites**. | Empty/onboarding prompts to add a website. | |
| DB-02 | Open with websites + completed crawl. | Stat cards (sites, problems, scores) show numbers or "—" when unavailable. | |
| DB-03 | Change **Date range**. | Cards/charts reload for the period. | |
| DB-04 | Click each card / "view all" link. | Goes to the matching page with filters applied. | |
| DB-05 | Stop backend → reload → **Retry**. | Error then recovery. | |

---

## 5. Monitoring group

### 5.1 Websites `/websites`
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| WEB-01 | First visit. | "No websites yet" empty state + **Add a website** form. | |
| WEB-02 | Add with empty Name / URL. | "Website name is required.", "Website URL is required." | |
| WEB-03 | URL = `example.com`, `http://example.com`, `https://`. | "Enter a valid absolute URL…", "Only HTTPS URLs are supported.", "Enter a valid website host…". | |
| WEB-04 | Valid Name + `https://…` → **Add website**. | Row appears in **Your websites** table with Status + Verification. | |
| WEB-05 | Add beyond the plan limit. | 402 upgrade message (limit/used shown) with link to Billing. | |
| WEB-06 | Row → **Edit** → change name → **Save changes**; also test **Cancel**. | Row updates; Cancel restores add-form. | |
| WEB-07 | Row → **Verify**. | Verification instructions (DNS/meta/file); after placing token, verify succeeds; wrong token shows error. | |
| WEB-08 | Row → **Crawl** on unverified site. | Blocked with "verify first" (409) message. | |
| WEB-09 | Row → **Crawl** on verified site. | Crawl starts; status changes; On-Page shows progress. | |
| WEB-10 | Row → **View problems**. | `/problems` filtered to this website. | |
| WEB-11 | Row → **Archive** (no confirm by design). | Row removed/greyed; site disappears from selectors. | |
| WEB-12 | Log in as Member (User C). | Management actions hidden/disabled or rejected with permission message. | |

### 5.2 SEO issues `/seo` (and `/seo/classic`)
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| SEO-01 | Open; pick a website. | Issue summary + findings table. | |
| SEO-02 | Use **Search findings**, **Severity**, **Category**, **Status**, **Sort**. | Table filters; URL query updates; refresh keeps filters. | |
| SEO-03 | **Clear All** / **Clear filters**. | All filters reset. | |
| SEO-04 | Pagination **Next page / Previous page**. | Correct pages; buttons disabled at ends. | |
| SEO-05 | Open a finding row. | Detail panel with evidence + AI suggestion. | |
| SEO-06 | Select rows → **Ignore selected** → then **Reopen selected**; **Clear selection**. | Status changes; counts update. | |
| SEO-07 | As Member without rights. | "Access denied" state. | |
| SEO-08 | `/seo/classic`. | Classic SEO page loads. | |

### 5.3 Accessibility `/accessibility`
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| A11-01 | No websites. | "No websites yet" + **Go to websites**. | |
| A11-02 | Pick website → `/websites/:id/accessibility`. | Score + issues by WCAG level/severity. | |
| A11-03 | Open an issue → `/websites/:id/accessibility/issues/:findingId`. | Element, selector, WCAG rule, fix help. | |
| A11-04 | **Pages** → `/websites/:id/accessibility/pages`. | Per-page issue counts; links work. | |

### 5.4 Problems `/problems`
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| PRB-01 | No websites. | Empty state with **Add website**. | |
| PRB-02 | Crawl not finished. | **View crawl status** link. | |
| PRB-03 | Use **Problem filters** (website, source, severity, status New/Regressed/…). | List filters; sidebar badge count consistent. | |
| PRB-04 | **Refresh**, **Clear All / Clear filters**. | Works. | |
| PRB-05 | Select rows → **Bulk Actions** → each action; **Clear selection**. | Applied to selected only. | |
| PRB-06 | **Export**. | File downloads with current filters. | |
| PRB-07 | Open row → `/problems/:source/:id`. | Detail page with evidence, history. | |
| PRB-08 | Detail → **Fix** → `/problems/:source/:id/fix` Guided Fix: walk sections **Problem → Impact → Evidence → Fix**. | Each section loads; marking fixed may require verification (409 `FIX.VERIFICATION_REQUIRED` message). | |
| PRB-09 | `/websites/:id/problems`. | Redirects to `/problems` filtered by that website. | |

### 5.5 Fix Center `/fix-center`
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| FIX-01 | Views: **All** / **Assigned to me**. | Lists differ correctly. | |
| FIX-02 | Summary cards load ("Loading summary…" then numbers). | | |
| FIX-03 | Filters + **Clear filters**; **Show marks** toggle. | Works. | |
| FIX-04 | Open rule group → `/fix-center/rules/:ruleCode`. | All affected pages for that rule; bulk fix actions. | |

### 5.6 History `/history` (Baseline & Regression History)
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| HIS-01 | No websites / no comparisons. | "No websites" / "No comparisons yet". | |
| HIS-02 | Pick website. | Latest comparison trend + Comparison history table. | |
| HIS-03 | Filter classification **All / New / Regressed / Resolved / Unchanged**; **Search comparison items**. | Items filter. | |
| HIS-04 | Open **Comparison detail**. | Items with Rule, Source, Classification. | |

### 5.7 Reports `/reports` (Weekly reports)
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| RPT-01 | No reports. | "No reports yet". | |
| RPT-02 | Report history table (Website, Generated, New/Regressed/Resolved, Status). | Data matches History. | |
| RPT-03 | **Email delivery status** (Recipient, Sent at, Status). | Shows sent/failed per recipient. | |

---

## 6. On-Page SEO `/on-page-seo`

First pick a **Website** in the website selector (URL gets `?websiteId=`). An **unverified** site shows **Verify this website** → `/websites`.
Section tab bar (test each, in order):

### 6.1 Overview
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| ON-01 | Switch websites in selector. | All widgets reload; tab links keep `websiteId`. | |
| ON-02 | Metric cards: Pages fetched, Errors, Warnings, Info; URL status donut; issues-by-severity chart; top issues; top affected pages; recent crawl history; **Last crawl**. | Numbers consistent with sub-tabs. | |
| ON-03 | **Refresh**; quick links (Websites, SEO Issues, Accessibility, Problems, Weekly Reports). | Work and keep website filter. | |
| ON-04 | Page limit meter / plan limit notice. | Shows used/limit; upgrade link when near/over. | |

### 6.2 Crawl & Discovery (`/on-page-seo/crawl-discovery`)
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| CR-01 | **Start crawl** dialog: choose sources (sitemap, links…), post-crawl modules (e.g. Page Performance – counts against plan), start. | Crawl starts; progress chart and breakdown update. | |
| CR-02 | While running → **Cancel audit** (dialog confirm). | Status becomes cancelled. | |
| CR-03 | **Schedule** dialog → set frequency → save. | Schedule saved; visible in Audit schedules. | |
| CR-04 | Crawl config / policy panel (Prevent SSRF, Follow redirects…). | Shows current policy. | |
| CR-05 | **More actions** menu; **View crawl history** → `/on-page-seo/crawl-history`. | History list; open a run. | |
| CR-06 | Start a second crawl while one runs. | Blocked with clear message (409). | |

### 6.3 Page Facts
Sub-tabs: **Pages · Headings · Images · Links · Structured Data · Response**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| PF-01 | Click each sub-tab. | Table per tab; filters/search/pagination work. | |
| PF-02 | Open a page → `/on-page-seo/page-facts/:crawlPageId`. | Full facts for that URL. | |

### 6.4 Technical SEO & Indexability
Sub-tabs: **Rule Results · Indexability · Canonicals · Redirects · Robots · Response & Headers**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| TS-01 | Each sub-tab; filters (Severity, Status, Category, Indexability, Canonical Status, Robots). | Correct data; counts match Overview. | |

### 6.5 Metadata & Headings
Sub-tabs: **Pages · Metadata Issues · Heading Issues · Recommendations**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| MD-01 | Each sub-tab + filters. | Data loads. | |
| MD-02 | Open issue → detail tabs **Affected Pages · Example & Evidence · Rule Details · History**. | Each tab loads. | |

### 6.6 Content Quality
Sub-tabs: **Issues · Pages · Similarity · Recommendations**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| CQ-01 | Each sub-tab + filters. | Data loads. | |
| CQ-02 | Issue detail tabs **Affected Pages · Example & Evidence · Rule Details · History**. | Each loads. | |

### 6.7 Links & Images
Sub-tabs: **Link Issues · Image Issues · Internal Links · Images**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| LI-01 | Each sub-tab; counts on tabs match rows; filters (Link Status, Redirect, Link Type, Alt Text, Format). | Correct. | |
| LI-02 | Issue detail tabs (4). | Each loads. | |

### 6.8 Sitemaps
Sub-tabs: **Sitemaps · Sitemap URLs · Issues · Indexability**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| SM-01 | Each sub-tab; "Open sitemap URL" opens in new tab. | Correct. | |
| SM-02 | Sitemap detail tabs **Sitemap URLs · Validation · Source XML · Discovery · History**. | Each loads. | |
| SM-03 | Sitemap issue detail tabs **Affected URLs · Example & Evidence · Rule Details · History**. | Each loads. | |

### 6.9 Structured Data
Sub-tabs: **Issues · Affected Pages · Schema Entities · Schema Types · Validation History**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| SD-01 | Each sub-tab + filters. | Data loads. | |
| SD-02 | Issue row actions: **Mark as Fixed**, **Ignore this run**, **Reopen**, **Create Fix Task**. | Status changes; Mark as Fixed may require verification. | |
| SD-03 | Entity detail tabs **Structured Data Preview · Property Validation**. | Loads. | |

### 6.10 Keyword Mapping
Sub-tabs: **Overview · Keyword Mapping · Cannibalization · Mapping History**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| KM-01 | Each sub-tab. | Loads. | |
| KM-02 | Open candidate → `/keyword-mapping/candidates/:id`; accept/reject mapping. | Status saved, appears in Mapping History. | |

### 6.11 Recommendations
Sub-tabs: **Overview · Recommendations · AI Assistant · Versions & History · AI Usage · Settings**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| REC-01 | Each sub-tab. | Loads. | |
| REC-02 | **New** → `/recommendations/new`; form tabs **Basic Information · AI Suggestion (Optional) · Evidence · Related Issues · Versions · Review**; submit with missing required fields, then valid. | Validation then created. | |
| REC-03 | Open recommendation → detail tabs **Details · AI Suggestions · Evidence · Related Issues · Versions**; **Edit** → save. | New version recorded. | |
| REC-04 | AI Usage hits quota. | 402/429 message, no crash. | |

### 6.12 Page Performance
Sub-tabs: **Overview · Pages · Core Web Vitals · Recommendations · Reports · Schedule · Settings**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| PERF-01 | Each sub-tab. Reports/Schedule/Settings with `VITE_PERF_*_ENABLED=false`. | Those three show "not available yet" without a 404 call. | |
| PERF-02 | Page detail → tabs **Overview · Metrics · Issues · Recommendations · History**. | Loads. | |
| PERF-03 | Page recommendations filter **All · LCP · INP · CLS · Other**; **Comparison**; **Improvement history**. | Loads. | |
| PERF-04 | **Fix plans** → plan detail → item → guide tabs **Implementation Guide · Code Example · Resources · Before/After Example**; plan **History**. | Loads; status updates saved. | |

### 6.13 Audit Monitoring
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| AM-01 | Audit Monitoring overview + trend chart. | Loads. | |
| AM-02 | **Audit history** → tabs **Audit Snapshots · Comparison History**. | Loads. | |
| AM-03 | Snapshot detail tabs **Summary · Issues · Recommendations · Pages · Log & Details**. | Loads. | |
| AM-04 | **Compare audits**: pick two snapshots → compare → detail tabs **Metric Comparison · Issue Changes · Page Changes**. | Diff is correct; same snapshot twice blocked. | |
| AM-05 | **Issue lifecycle** list → detail. | Status timeline shown. | |
| AM-06 | **Audit schedules**: list → **New** → validate → save → detail → **Edit** → save. | CRUD works. | |
| AM-07 | **Audit notifications** settings → save; **Notification history**. | Saved; history lists sends. | |
| AM-08 | **Retention** settings → **Cleanup status** → **Cleanup history**. | Loads. | |

### 6.14 Reports
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| OR-01 | Reports list; **New report** → `/reports/new` → choose sections/format → create. | Report generated; appears in list. | |
| OR-02 | Open report `/reports/:id`; **Exports** `/reports/exports` → download. | File downloads. | |

### 6.15 Website changes (CMS)
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| CMS-01 | Overview → **Connect CMS** → fill credentials → test/save (also wrong credentials). | Connection saved / clear error. | |
| CMS-02 | Connections list → connection detail. | Loads; disconnect works. | |
| CMS-03 | CMS recommendations → **Preview** a change. | Before/after preview. | |
| CMS-04 | **Approval** → **Progress** → **Results** → **Rollback**. | Each step works; rollback restores. | |
| CMS-05 | **Audit logs**. | Every change listed with user and time. | |

### 6.16 Settings
Sections: **Crawl Schedule · Auto-Run Modules · Crawl Scope · Advanced Settings · Notifications**
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| OS-01 | Change a value in each section → Save → reload. | Values persist. | |
| OS-02 | Invalid values (e.g. negative limits). | Validation errors. | |

---

## 7. Off-Page SEO `/off-page-seo`

Module tab bar: **Overview · Discovery & Crawl · Backlinks · Competitor Intelligence · Backlink Quality · AI SEO Strategy Agent · Opportunity Discovery · Outreach & Prospect CRM · Content & Linkable Assets · Campaigns · Monitoring & Alerts · SEO-to-Lead ROI · AI Growth Manager**.
**Setup / Manage** menu (or **View setup** for read-only users): **Configuration · Websites · Access & Entitlements · Audit Logs**.

### 7.1 Overview & Setup
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| OFF-01 | Overview tab. | Module status cards; plan entitlements. | |
| OFF-02 | Setup → **Configuration**; future tabs (AI & Execution, Monitoring, Notification) shown as coming soon. | Save settings works. | |
| OFF-03 | Setup → **Websites**: enable/disable sites for Off-Page. | Saved. | |
| OFF-04 | Setup → **Access & Entitlements**. | Shows plan features; locked features show upgrade. | |
| OFF-05 | Setup → **Audit Logs**: pagination. | Lists configuration changes. | |
| OFF-06 | As Member. | Menu says **View setup**; edits disabled. | |

### 7.2 Discovery & Crawl — tabs: Overview · Discovery Runs · Discovered Domains · Discovered Pages · Sources & Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| DIS-01 | Each tab. | Loads. | |
| DIS-02 | **New run** `/discovery/new` → fill → start. | Run listed; open run detail. | |
| DIS-03 | Domain detail; Page detail sections **Overview · Metadata · Headings · Links · Crawl Details · Errors**. | Loads. | |
| DIS-04 | Sources & Settings → change → save. | Persists. | |

### 7.3 Backlinks
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| BL-01 | Backlinks dashboard tab. | Totals. | |
| BL-02 | **Extract Backlinks** → start → extraction run page progress. | Completes; results listed. | |
| BL-03 | Backlinks list tabs **All Backlinks · Active · Lost · Broken · Discovered**. | Counts match. | |
| BL-04 | Backlink detail tabs **Overview · Verification Checks · History**. | Loads. | |
| BL-05 | **Verification & Monitoring** settings; **Verification checks** list. | Saved; list loads. | |

### 7.4 Competitor Intelligence — tabs: Overview · Competitors · Comparison · Link Gaps · Analysis History · Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| CI-01 | Competitors → **Add** (`/competitors/new`) with invalid then valid domain. | Validation; created. | |
| CI-02 | Edit (`/competitors/:id/edit`) → save; delete. | Works. | |
| CI-03 | Competitor detail tabs **Overview · Backlinks · Common Domains · Link Gaps · Analysis**. | Loads. | |
| CI-04 | Comparison; Link Gaps → gap detail; Analysis history → analysis detail; Settings save. | Loads / saves. | |

### 7.5 Backlink Quality — tabs: Overview · Backlink Scores · Scoring Rules · History
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| QL-01 | Backlink Scores → open score drawer tabs **Overview · Score Breakdown · Evidence · History**. | Loads. | |
| QL-02 | Scoring Rules → **New** → save; edit; disable. | CRUD works. | |
| QL-03 | History → execution detail. | Loads. | |

### 7.6 AI SEO Strategy Agent — tabs: Overview · Strategies · Action Plan · Recommendations · Runs & History · Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| ST-01 | **Generate** strategy → run progresses. | Run in Runs & History; run detail. | |
| ST-02 | Strategy details tabs **Overview · Action Plan · Recommendations · Evidence · Runs & History**. | Loads. | |
| ST-03 | Recommendation drawer tabs **Recommendation · Supporting Evidence · Planning · AI Provenance**. | Loads. | |
| ST-04 | **Review** page: approve/reject items. | Status saved. | |

### 7.7 Opportunity Discovery — tabs: Overview · Opportunities · Evidence · Duplicates · Outreach · History · Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| OP-01 | **Discover** wizard → step through → run. | Run page shows progress. | |
| OP-02 | Opportunity detail → **Evidence**, **Score**. | Loads. | |
| OP-03 | Duplicates → group detail → merge/dismiss. | Works. | |
| OP-04 | History → **Activity**; Settings save. | Works. | |

### 7.8 Outreach & Prospect CRM — tabs: Overview · Prospects · Outreach · Follow-ups · Activities · Suppression List · Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| OUT-01 | Prospects → **New prospect** (validate email) → save → profile → edit. | CRUD works. | |
| OUT-02 | Outreach campaigns → **New campaign** → save. | Listed. | |
| OUT-03 | Follow-ups; Activities (communication history). | Loads. | |
| OUT-04 | Suppression List → **Add to Suppression**; try to contact a suppressed prospect. | Contact blocked. | |
| OUT-05 | Settings sections **General · Integrations · Email Templates · Follow-up Rules · Suppression Rules · Compliance**. | Each saves. | |

### 7.9 Content & Linkable Assets — tabs: Dashboard · Content Library · Review & Approval · Templates · Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| CT-01 | Library tabs **All Assets · Drafts · In Review · Approved · Published · Archived**. | Filter works. | |
| CT-02 | **Create** wizard → generate → asset page → generation detail. | Asset created. | |
| CT-03 | Editor tabs **Editor · AI Suggestions · SEO Analysis · Sources**; save. | New version. | |
| CT-04 | Versions → **Compare** two versions. | Diff shown. | |
| CT-05 | Review tabs **All · Pending Review · In Review · Completed · Cancelled**; open review → approve/request changes. | Status changes. | |
| CT-06 | **Publish** an approved asset. | Status Published. | |
| CT-07 | Settings tabs **General · AI Configuration · Publishing · Compliance**; Templates. | Saves. | |

### 7.10 Campaigns — tabs: Overview · Campaigns · Approval Queue · Activities · Performance · Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| CP-01 | **New** campaign wizard → save; **Edit**. | Created/updated. | |
| CP-02 | Campaign detail tabs **Overview · Items · Approvals · Outreach & Replies · Content & Publication · Backlink Verification · Performance · Activities**. | Loads. | |
| CP-03 | Item detail `/items/:itemId`. | Loads. | |
| CP-04 | Approval Queue type filter **All · Outreach · Paid Placement · Partnership · Other** → approval detail → approve/reject. | Works. | |

### 7.11 Monitoring & Alerts — tabs: Overview · Alerts · Backlinks · Change History · Schedules · Settings
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| MON-01 | Overview: monitoring status, last check; **Run Now**. | Button shows "Starting…"; check runs. | |
| MON-02 | Alerts filter tabs **All · New / Open · Lost · Acknowledged · In Progress · Resolved · Dismissed · Snoozed**. | Filter works. | |
| MON-03 | Alert detail tabs **Change History · Related Backlink · Change Evidence · Activities**; acknowledge / resolve / snooze / dismiss. | Status changes. | |
| MON-04 | Backlinks; Change History; Schedules. | Load. | |
| MON-05 | Settings sub-tabs **Monitoring · Alert Rules · Notifications · Integration** → save each. | Persists. | |
| MON-06 | User without permission. | "You don't have permission to manage backlinks." | |

### 7.12 SEO-to-Lead ROI — tabs: Overview · Campaign Performance · Referral Traffic · Leads & Conversions · Costs · ROI · Attribution · Integrations · Reports
| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| ROI-01 | Period selector (preset + custom range; incomplete custom range message). | All tabs reload; freshness badge (Up to date / Stale). | |
| ROI-02 | Each tab. | Loads; unavailable values show "Not available". | |
| ROI-03 | Costs status tabs **All Costs · Estimated · Approved · Committed · Invoiced · Paid**; add a cost. | Works. | |
| ROI-04 | Integrations → **Sync history**; Snapshots; Reports. | Loads. | |
| ROI-05 | Old URLs `/roi/overview`, `/roi/campaigns`, `/roi/referral`, `/roi/leads`, `/roi/insights`. | Redirect to new tabs. | |

---

## 8. AI & Automation (AI Growth Manager)

Tabs: **Overview · Agents · Tasks · Workflows · Executions · Approval Queue · Strategy · Usage & Cost · Settings** (+ Audit). Sidebar shortcuts: AI Growth Manager, Workflows, Agent Tasks, Executions.

| ID | Steps | Expected | Result |
|----|-------|----------|--------|
| GM-01 | Overview. | Agent status, recent executions. | |
| GM-02 | Agents → agent detail tabs **Overview · Capabilities & Permissions · Tasks · Executions · Usage & Cost · Activity / Audit**. | Loads. | |
| GM-03 | Tasks → **Create** → validate → save → detail tabs **Overview · Inputs & Context · Executions / Attempts · Results & Evidence · Activity / Audit** → Edit. | CRUD works. | |
| GM-04 | Workflows → **Create** (builder) → save → detail tabs **Overview · Workflow Definition · Versions · Executions · Settings / Trigger · Activity / Audit** → Edit. | Works; if backend lacks support, page says "Not available yet". | |
| GM-05 | Executions → execution detail. | Steps/logs. | |
| GM-06 | Approval Queue → approval detail → approve / reject. | Status updates. | |
| GM-07 | Strategy; Usage & Cost; Settings (save); Audit. | Load / save. | |
| GM-08 | Sidebar shortcuts highlight the correct item. | | |

---

## 9. Account

| ID | Page | Steps | Expected | Result |
|----|------|-------|----------|--------|
| ACC-01 | Create workspace `/organizations/new` | Empty name → "Workspace name is required."; valid → **Create workspace** ("Creating…"). | New workspace becomes active in selector. | |
| MEM-01 | Members `/settings/members` | As Owner: **Add a member** with invalid email, then `teammate@company.com`. | Validation; member added to **Team members** table. | |
| MEM-02 | Members | Owner changes role **Member / Admin / Owner**. | Saved. | |
| MEM-03 | Members | Remove a member (no confirm by design). | Removed. | |
| MEM-04 | Members | As Admin: can add/remove, **cannot** change roles. As Member: read-only. | Correct permissions. | |
| MEM-05 | Members | Remove yourself / last Owner. | Blocked with message. | |
| NOT-01 | Notifications `/settings/notifications` | Toggle **Weekly report** and **Critical alerts** → save → reload. | Persists. | |
| BIL-01 | Billing `/billing` (also `/settings/billing`) | Check **Current plan**, **Usage this period**, **Plan allowances**, **Compare plans**. | Matches backend plan. | |
| BIL-02 | Billing | **Upgrade** to paid plan. | "Your plan has been upgraded." or payment flow; if payments off → "Payments aren't available right now…". | |
| BIL-03 | Billing | **Cancel plan**. | "Cancellation scheduled" / "Cancels at the end of the billing period". | |
| BIL-04 | Billing | **Resume plan**. | "Your plan has been resumed." | |
| BIL-05 | Billing | Hit a limit elsewhere (e.g. add website) → follow upgrade link. | Lands on Billing. | |
| PWD-01 | Change password `/settings/password` | Empty → 3 required errors; wrong current password; mismatched confirm. | Errors shown. | |
| PWD-02 | Change password | Valid → **Update Password** ("Updating…"). | "Password changed successfully!"; log out/in with new password. | |
| PRF-01 | Edit profile `/settings/profile` | Open. | Placeholder page (not built yet). | |

---

## 10. Cross-cutting checks

### 10.1 Roles (repeat key flows as Owner / Admin / Member)
| ID | Check | Expected | Result |
|----|-------|----------|--------|
| ROLE-01 | Member tries add/edit/archive website, manage members, change billing, Off-Page setup. | Hidden/disabled or permission message — never a silent failure. | |
| ROLE-02 | Switch workspace where user has a different role. | UI permissions update. | |

### 10.2 Backend error handling (use DevTools "Override response" or backend test data)
| ID | Code | Expected UI | Result |
|----|------|-------------|--------|
| ERR-01 | 402 | Upgrade message with feature, limit, used + link to Billing. | |
| ERR-02 | 409 `FIX.VERIFICATION_REQUIRED` | Message asking to verify site/fix first. | |
| ERR-03 | 412 / 428 | "Item changed by someone else, reload" style message. | |
| ERR-04 | 422 | Field errors shown as one message in the red form alert. | |
| ERR-05 | 429 | "Too many requests, try later". | |
| ERR-06 | 500 / network down | Friendly error + Retry; no white screen (ErrorBoundary). | |
| ERR-07 | 401 | Silent refresh once, then session-expired → login. | |

### 10.3 Browsers & devices
| ID | Check | Result |
|----|-------|--------|
| BRW-01 | Chrome (latest) – full run | |
| BRW-02 | Edge (latest) – smoke | |
| BRW-03 | Firefox (latest) – smoke | |
| BRW-04 | Safari / iOS – smoke | |
| BRW-05 | Widths 375 / 768 / 1280 / 1920 px | |

### 10.4 Accessibility (manual)
| ID | Check | Result |
|----|-------|--------|
| ACX-01 | Whole app usable with keyboard only (Tab / Shift+Tab / Enter / Esc). | |
| ACX-02 | Dialogs and drawers trap focus and return focus on close. | |
| ACX-03 | Tables have captions/`aria-label`; tab bars announce selected tab (screen reader: NVDA/VoiceOver). | |
| ACX-04 | Toasts / status messages are announced (`aria-live`). | |
| ACX-05 | Text contrast readable; zoom to 200 % without lost content. | |

### 10.5 Branding & storage (FE-REN-001)
| ID | Check | Result |
|----|-------|--------|
| BR-01 | No "DevGrowth" / "SpocDev" text, logo or tab title anywhere in UI. | |
| BR-02 | Favicon and `manifest.webmanifest` show SpocOrbit. | |
| BR-03 | Put old `dg.*` / `devgrowth.*` keys in Local Storage, reload. | Moved to `spocorbit.*`, old keys removed. | |

---

## 11. End-to-end user journey (run last, in one session)
1. Register User A → verify email → log in.
2. Create workspace → add Website 1 → verify it → start crawl from **On-Page SEO → Crawl & Discovery**.
3. When crawl finishes: check **Overview** numbers → open **Technical SEO**, **Metadata & Headings**, **Links & Images** issues.
4. Go to **Problems** → open one → **Guided Fix** → mark fixed → re-crawl → check it shows **Resolved** in **History**.
5. Check **Reports** shows the weekly report and **Notifications** settings are applied.
6. Invite User C as Member → log in as User C → confirm read-only rights.
7. Off-Page: add a competitor → run discovery → extract backlinks → check **Backlink Quality** scores → create an outreach prospect → create a campaign.
8. AI Growth Manager: create a task → run → approve in **Approval Queue** → see it in **Executions**.
9. Billing: upgrade → limits increase → cancel → resume.
10. Change password → log out → log in with new password.

---

## 12. Sign-off
| Area | Total | Pass | Fail | Blocked | Tester | Date |
|------|------:|-----:|-----:|--------:|--------|------|
| 1 Public site | | | | | | |
| 2 Authentication | | | | | | |
| 3 App shell | | | | | | |
| 4 Dashboard | | | | | | |
| 5 Monitoring | | | | | | |
| 6 On-Page SEO | | | | | | |
| 7 Off-Page SEO | | | | | | |
| 8 AI & Automation | | | | | | |
| 9 Account | | | | | | |
| 10 Cross-cutting | | | | | | |
| 11 E2E journey | | | | | | |

## 13. Defect log
| Bug # | Test ID | Page URL | Steps to reproduce | Expected | Actual | Severity (Critical/High/Medium/Low) | Screenshot | Status |
|-------|---------|----------|--------------------|----------|--------|-------------------------------------|------------|--------|
| | | | | | | | | |
