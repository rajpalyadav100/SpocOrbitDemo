# SpocOrbit — Release 1 (On-Page SEO) Manual Test Script

**Release strategy**

| Release | Scope | Gate to go live |
|---|---|---|
| **Release 1 — On-Page SEO** (this document) | Public site, sign-up/login, workspace, websites + ownership verification, **all 17 On-Page SEO tabs**, shared modules (SEO issues, Accessibility, Problems, Fix Center, History, Reports), account (members, billing, notifications, password) | Every **P1** case passes, no open Critical/High defects, and the script has been run with real pilot users |
| **Release 2 — Off-Page SEO** (Section 14 here, plus `MANUAL-TEST-PLAN.md` §7) | Backlinks, Discovery, Monitoring, Competitor Intelligence, Quality, Strategy, Opportunities, Outreach, Content, Campaigns, ROI, AI Growth Manager | Start only after Release 1 has been stable with real users (see §13 Stabilisation checklist) |

> The user manual with diagrams and worked examples is in [doc/USER-MANUAL-ONPAGE-SEO.md](doc/USER-MANUAL-ONPAGE-SEO.md). Read it once before testing.

**How to use this script**
- Work **top to bottom**. Later sections need data created by earlier ones (user → workspace → website → verified → crawl → results).
- Each row: do the **Step**, compare with **Expected**, write **P** (pass), **F** (fail), **B** (blocked) or **N/A** in the **Result** column.
- **Priority:** P1 = must pass for launch · P2 = should pass · P3 = nice to have.
- Log every **F** in the Defect Log (§15) with the case ID, e.g. `ON-CD-04`.

---

## 0. Setup

### 0.1 Environment

| ID | Step | Expected | Result |
|---|---|---|---|
| ENV-01 | Start the backend (`../SpocOrbit.Platform`) so it listens on `http://localhost:5080`. | API is reachable. | |
| ENV-02 | In this folder run `npm install`, then `npm run dev`. | Vite prints `http://localhost:5173`. | |
| ENV-03 | Open `http://localhost:5173` in the latest Chrome. Open DevTools → **Console** and **Network**. | Home page loads; no red console errors. | |
| ENV-04 | Check `.env` (copy of `.env.example`): `VITE_API_BASE_URL=/api`. Leave `VITE_PERF_REPORTS_ENABLED`, `VITE_PERF_SCHEDULE_ENABLED`, `VITE_PERF_SETTINGS_ENABLED` = `false` unless the backend supports them. | Values noted in the test report. | |
| ENV-05 | Repeat key P1 flows in **Edge** and **Firefox** at the end (§12). | Same behaviour. | |

### 0.2 Test data — fill in before you start

| Item | Example | Your value |
|---|---|---|
| User A — **Owner** (new sign-up) | `owner.r1@yourcompany.com` / `Test@12345` | |
| User B — **Admin** | `admin.r1@yourcompany.com` | |
| User C — **Member** | `member.r1@yourcompany.com` | |
| Real mailbox for verify/reset emails | the inbox of User A | |
| Workspace name | `Acme Test Workspace` | |
| **Website 1**: HTTPS site you control, 20–100 pages, where you can add a `<meta>` tag to the home page | `https://staging.acme-bakery.com` | |
| **Website 2**: a second site (for switching tests) | `https://blog.acme-bakery.com` | |
| A site with known problems (missing H1, missing alt, broken link, no sitemap) | your own staging copy with seeded defects | |
| Plans available | Free + one paid plan | |

**Seed these defects on Website 1 before crawling.** They let you check every On-Page tab with known answers:

| Page on Website 1 | Seeded defect | Tab where it must appear |
|---|---|---|
| `/about` | No `<title>` | Metadata & Headings |
| `/contact` | Two `<h1>` tags | Metadata & Headings |
| `/products` | `<img src="cake.jpg">` with no `alt` | Links & Images |
| `/menu` | Link to `/old-page` (returns 404) | Links & Images |
| `/thin` | Only 40 words of text | Content Quality |
| `/cakes` and `/cakes-2` | Same body text | Content Quality (similarity) / Keyword Mapping (cannibalization) |
| `/private` | `<meta name="robots" content="noindex">` | Technical SEO & Indexability |
| `/products` | Broken JSON-LD (`"@type": "Product"` with no `name`) | Structured Data |
| `/sitemap.xml` | Lists `/old-page` (404) | Sitemaps |

### 0.3 Page smoke check — run on EVERY page, record only differences

1. The browser tab title is right and says **SpocOrbit** (no "DevGrowth"/"SpocDev").
2. Breadcrumb + title + description are correct; breadcrumb links work.
3. **Loading** text or skeleton appears, then the data.
4. **Empty** state shows a title + grey help text, never a blank card.
5. **Error** state: stop the backend, press F5 → friendly message + **Retry**. Start the backend, click **Retry** → data loads.
6. No red Console errors; no unexpected red Network calls.
7. **Back/Forward** keep the right tab; **F5** on a deep link (e.g. `?tab=pages`) reopens the same tab.
8. At phone width (DevTools, 375 px) there is no sideways page scroll; tables scroll inside their own box.
9. Keyboard: **Tab** reaches every control with a visible focus ring; **Enter/Space** activates; **Esc** closes dialogs.

---

## 1. Public website (signed out)

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| PUB-01 | P1 | Open `/`. | Home page with header, hero, footer. "Sign in" and "Sign Up Free" are visible. | |
| PUB-02 | P2 | Click every header menu link: Features, On-Page SEO feature, Off-Page SEO feature, AI Growth, SEO Reporting, Integrations, Pricing, About, Contact, Blog, Case Studies, Help, Security. | Each page opens; no 404. | |
| PUB-03 | P2 | Click every footer link: Privacy Policy, Terms, Cookie Policy, Refund Policy, Sitemap. | Each page opens. | |
| PUB-04 | P3 | Open `/privacy`, `/cookies`, `/refund`. | Redirect to the new policy URLs. | |
| PUB-05 | P2 | Open `/this-does-not-exist`. | Branded 404 page; the URL stays the same; "Home" link works. | |
| PUB-06 | P1 | While signed out, open `/dashboard`. | Redirect to `/login`. | |
| PUB-07 | P3 | Contact page: submit empty → errors; submit valid data. | Field errors, then a success message. | |

## 2. Sign-up, email verification, login

**Example:** Full Name `Asha Test`, Company `Acme Bakery`, Work Email `owner.r1@yourcompany.com`, Password `Test@12345`.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| AUTH-01 | P1 | `/register` → click **Create account** with all fields empty. | Error under each field: Full Name, Company / Organization, Work Email, Password. Nothing is sent. | |
| AUTH-02 | P1 | Enter `abc` in Work Email and `123` in Password. | "Enter a valid email" and password-rules errors. | |
| AUTH-03 | P1 | Enter the example data → submit. | Goes to `/verify-email` ("check your inbox"). | |
| AUTH-04 | P2 | Register again with the same email. | Friendly "email already registered" error. | |
| AUTH-05 | P1 | Open the email → click the verify link. | Lands on the "Email verified" success page with a sign-in link. | |
| AUTH-06 | P2 | `/verify-email/resend` → enter the email → submit. | "Sent" message; a second email arrives. | |
| AUTH-07 | P1 | `/login` with a wrong password. | "Invalid email or password". Password is not shown in the URL or console. | |
| AUTH-08 | P1 | Log in with the right credentials. | Goes to `/dashboard` (or to "Create a workspace" if there is none). | |
| AUTH-09 | P1 | Forgot password: `/forgot-password` → email → open link → `/reset-password` → new password `Test@67890`. | Success; the old password fails and the new one works. | |
| AUTH-10 | P2 | Reuse the same reset link. | "Link expired/invalid" message. | |
| AUTH-11 | P1 | DevTools → Application → Cookies / Local Storage. | Auth cookies are **HttpOnly**; no access token is stored in Local Storage. | |
| AUTH-12 | P2 | Delete the auth cookies, then click any sidebar link. | Session-expired notice → back to `/login`. | |
| AUTH-13 | P1 | User menu (top right) → **Sign out**. | Back to `/login`; Back button does not show app data. | |

## 3. Workspace and app shell

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| WS-01 | P1 | First login with no workspace → **Create a workspace** → Workspace name empty → submit. | Required error. | |
| WS-02 | P1 | Workspace name `Acme Test Workspace` → submit. | Workspace is created and selected; the Dashboard opens. | |
| WS-03 | P2 | Create a second workspace `Acme QA 2` (`/organizations/new`). Switch between them in the **Workspace selector**. | The data on every page changes to the selected workspace. | |
| SH-01 | P1 | Sidebar groups: **Overview** (Dashboard), **Monitoring** (On-Page SEO, Off-Page SEO, Websites, SEO issues, Accessibility, Problems, Fix Center, History, Reports), **AI & Automation**, **Account** (Members, Notifications, Billing, Change password). | Every link opens its page; the active link is highlighted. | |
| SH-02 | P2 | Problems / Fix Center items in the sidebar. | They show count badges once data exists. | |
| SH-03 | P2 | Resize to 375 px. | The sidebar collapses behind a menu button; the menu opens and closes. | |

## 4. Dashboard `/dashboard`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| DB-01 | P1 | New workspace, no websites. | Empty state that prompts you to add a website. | |
| DB-02 | P1 | After the first crawl (§6). | Stat cards (websites, issues, score…) show non-zero numbers that match the On-Page Overview. | |
| DB-03 | P2 | Stop the backend → F5 → **Retry** after restart. | Error + Retry works. | |

## 5. Websites `/websites` — add and verify ownership

**Example:** Name `Acme Bakery Staging`, URL `https://staging.acme-bakery.com`.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| WEB-01 | P1 | Click **Add** with Name and URL empty. | Required errors. | |
| WEB-02 | P1 | URL `staging.acme-bakery` (no scheme) or `ftp://x`. | "Enter a valid http(s) URL". | |
| WEB-03 | P1 | Enter the example → **Add**. | A row appears in **Your websites**: Status Active, Verification **Unverified**. | |
| WEB-04 | P2 | Add the same URL again. | Duplicate error. | |
| WEB-05 | P1 | Row → **Verify** → **Get verification code**. | A `<meta name="…" content="…">` tag is shown with a **Copy** button. Copy → label changes to "Copied". | |
| WEB-06 | P1 | Click **Verify now** BEFORE adding the tag to the site. | Verification **Failed** with a clear reason. | |
| WEB-07 | P1 | Paste the meta tag into the `<head>` of the home page, deploy, click **Verify now**. | Status changes to **Verified**. | |
| WEB-08 | P1 | Row → **Edit** → change Name to `Acme Bakery (Staging)` → Save. **Cancel** on a second edit. | The name updates; Cancel discards the change. | |
| WEB-09 | P2 | Add Website 2 and leave it **Unverified**. | Used in ON-OV-03. | |
| WEB-10 | P2 | Row → **View problems**. | Opens `/websites/{id}/problems` filtered to that site. | |
| WEB-11 | P2 | Archive Website 2 (later, after §6). | It leaves the active list and is no longer offered in website pickers. | |
| WEB-12 | P2 | At Free-plan limits, add one more website than allowed. | 402 upgrade message ("upgrade required", limit/used) with a **View plans** link. | |

---

## 6. ON-PAGE SEO — tab-by-tab (core of Release 1)

Open **Sidebar → Monitoring → On-Page SEO**. Every On-Page page has the same tab bar, in this order:

`Overview · Crawl & Discovery · Page Facts · Technical SEO & Indexability · Metadata & Headings · Content Quality · Links & Images · Sitemaps · Structured Data · Keyword Mapping · Recommendations · Page Performance · Audit Monitoring · Reports · Website changes · Settings`

**General checks for the tab bar**

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-NAV-01 | P1 | Click every tab from left to right. | Each opens; the active tab is highlighted; the URL keeps `?websiteId=…`. | |
| ON-NAV-02 | P1 | Choose Website 1 in the website selector, then change tabs. | The selected website stays the same on every tab. | |
| ON-NAV-03 | P2 | Copy a tab URL, open it in a new browser tab. | Same website and tab. | |
| ON-NAV-04 | P2 | Tablet width (768 px). | The tab bar scrolls sideways; no overlap. | |

### 6.1 Overview `/on-page-seo`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-OV-01 | P1 | Open with no websites in the workspace. | Empty state with a **Go to Websites** link. | |
| ON-OV-02 | P1 | Select Website 1 (verified), no crawls yet. | "No crawl yet" state; **Start Crawl** is enabled. | |
| ON-OV-03 | P1 | Select Website 2 (unverified). | **Start Crawl** is disabled and a **Verify this website** link is shown. | |
| ON-OV-04 | P1 | Website 1 → **Start Crawl**. | **Start a crawl?** dialog names "Acme Bakery (Staging)". | |
| ON-OV-05 | P2 | In the dialog press **Cancel**, then **Esc**. | The dialog closes; no crawl starts (check Network). | |
| ON-OV-06 | P1 | **Start Crawl** → **Start crawl**. | The button shows "Starting…", then "Crawl in progress" (disabled). The **Crawl Progress** card shows Queued → Running. | |
| ON-OV-07 | P1 | Wait for the crawl to finish (use **Refresh**). | **Last crawl** shows date/time; cards show **Severity summary**, **Top On-Page SEO Issues**, **Top Pages with Issues**, **URL Status**, **Indexability Summary**. | |
| ON-OV-08 | P1 | Compare with the seeded defects (§0.2). | "Missing title", "Multiple H1", "Missing alt" etc. are in Top Issues. | |
| ON-OV-09 | P2 | Click a top issue / top page. | Opens the matching module tab, filtered. | |
| ON-OV-10 | P2 | **Audit History Trend** → period: Last 6 / 10 / 30 Audits. | The chart redraws; a data-table alternative exists for screen readers. | |

### 6.2 Crawl & Discovery `/on-page-seo/crawl-discovery`

Page title: **Crawl Orchestration & Safe URL Discovery**.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-CD-01 | P1 | Open the tab. | Stat cards: **Pages Discovered, Pages Fetched, Errors, Warnings, Info**. Panels: **Crawl Configuration**, **Crawl Policy & Safety**, **Discovery Sources**, **Crawl Progress**, **Pages in this crawl**, **Recent Audit Runs**. | |
| ON-CD-02 | P1 | **Crawl Configuration** → **Edit**. | Dialog with fields: Seed URLs, Max Pages, Max Depth, Concurrency (threads), Rate Limit per host (req/sec), Time Limit (minutes), Max Page Size (MB), Crawl Source (Homepage / Sitemap). | |
| ON-CD-03 | P1 | Example: Max Pages `50`, Max Depth `3`, Concurrency `2`, Rate Limit `1`, Time Limit `10`, Seed URL `https://staging.acme-bakery.com/menu` → Save. | Saved; the panel shows the new values after F5. | |
| ON-CD-04 | P1 | Negative: Max Pages `0`, `-5`, `abc`; Seed URL on a **different domain** (`https://google.com`). | Validation errors; it does not save. | |
| ON-CD-05 | P2 | Max Pages above the plan limit (e.g. `100000`). | Plan-limit message (and/or **View plans** link). | |
| ON-CD-06 | P1 | **Crawl Policy & Safety** panel. | Shows Respect robots.txt, Follow redirects, Block private & reserved IPs, Prevent SSRF & DNS rebinding as ON. | |
| ON-CD-07 | P1 | **Start Audit** → confirm. | Progress chart moves; the "Audit in progress" button is disabled. | |
| ON-CD-08 | P1 | While running → **Cancel audit** → **Cancel this audit?** → **Keep running**. | The crawl continues. | |
| ON-CD-09 | P1 | **Cancel audit** → **Cancel Audit**. | Status = Cancelled; Start becomes enabled again. | |
| ON-CD-10 | P2 | **Pages in this crawl**: columns Page URL, Status, Discovered, Crawled; check **Skipped (plan limit)**. | Counts add up to Pages Discovered. | |
| ON-CD-11 | P2 | **Schedule** button. | Opens Audit Schedules (6.13). | |
| ON-CD-12 | P1 | **View crawl history** → `/on-page-seo/crawl-history`. | **Crawl History** table: Audit ID, Started At, Completed At, Status, Pages Fetched, Issues Found; **Refresh** works. | |
| ON-CD-13 | P2 | Start a crawl in two browser tabs at the same time. | Only one crawl runs (the second request keeps the existing one). | |

### 6.3 Page Facts `/on-page-seo/page-facts`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-PF-01 | P1 | Open; the **Audit Run** selector shows the latest crawl. | **Extraction Coverage** cards: Pages Extracted, HTML Pages, Successful, Partial, Failed, Skipped. | |
| ON-PF-02 | P1 | Filter tabs: All / HTML / Non-HTML / Has Issues / No Issues; search `about`. | The table filters; columns Page URL, Status, Title, Meta Description, H1 Count, Word Count, Links (Int/Ext), Images, Issues. | |
| ON-PF-03 | P1 | `/about` row → **View details**. | Detail page tabs: headings, links, images, structured data, response headers. Title shows "missing". | |
| ON-PF-04 | P2 | Structured-data row → **View JSON**. | Formatted JSON in a dialog. | |
| ON-PF-05 | P2 | When failed pages exist → **Retry failed pages**. | Re-extraction is queued; counts update. | |
| ON-PF-06 | P2 | Switch the Audit Run to an older crawl. | The table changes to that run. | |

### 6.4 Technical SEO & Indexability `/on-page-seo/technical-seo`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-TS-01 | P1 | Open. | Cards: Pages Analyzed, Rules Evaluated, Errors, Warnings, Info, Indexability Score. Charts: **Technical Issues by Category**, **Issues by Severity**, **Indexability Summary**. | |
| ON-TS-02 | P1 | Find `/private`. | Reported as noindex / not indexable. | |
| ON-TS-03 | P1 | Filter by Category, Severity, Status, Indexability, Canonical Status, Robots. | The table and counts change; **Clear** resets them. | |
| ON-TS-04 | P2 | **Rules** button. | **Technical SEO rules** dialog: Rule Code, Rule Name, Category, Default/Current Severity, Scope, Enabled, Version; **Close**. | |
| ON-TS-05 | P2 | **Rule Trend** chart: Last 6 Audits. | Trend line per rule. | |

### 6.5 Metadata & Headings `/on-page-seo/metadata-headings`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-MH-01 | P1 | Open. | Cards: Pages Analyzed, Pages with Title, Pages with Meta Description, Pages with H1, Metadata Issues, Heading Issues. **Heading Structure Summary**: Proper (Single H1), Missing H1, Multiple H1. | |
| ON-MH-02 | P1 | Check the seeded pages. | `/about` → Missing title; `/contact` → Multiple H1. | |
| ON-MH-03 | P1 | Filters: Issue Category, Severity, Priority, Status, Content Type, Indexability. | They work; pagination (Previous / Next page) works. | |
| ON-MH-04 | P1 | Row → **View issue**. | Issue detail: evidence (actual title/headings), affected pages, recommendation, history. | |
| ON-MH-05 | P1 | Fix `/about` on the site (add a title) → crawl again (6.2). | The issue goes to Resolved; the count drops by 1. | |

### 6.6 Content Quality `/on-page-seo/content-quality`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-CQ-01 | P1 | Open. | Cards: Pages Analyzed, Content Quality Score, Thin Content Pages, Pages with Main Content, Pages with Target Context, Similarity Candidates. Charts: Distribution, Issues by Category. | |
| ON-CQ-02 | P1 | `/thin` is listed as thin content; `/cakes` + `/cakes-2` as similar. | Correct. | |
| ON-CQ-03 | P1 | Similar-content issue → **View**. | **Primary Page (excerpt)** and **Similar Page (excerpt)** are shown side by side. | |
| ON-CQ-04 | P1 | Detail → **Create Fix Task**. | A task is created in Fix Center (check §7.4). | |
| ON-CQ-05 | P1 | **Mark as Fixed** → then **Reopen**. | Status changes and is recorded in Issue history. | |
| ON-CQ-06 | P2 | **Ignore Rule**. | The rule's issues are hidden/marked ignored; the change is reversible. | |

### 6.7 Links & Images `/on-page-seo/links-images`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-LI-01 | P1 | Open. | Cards: Internal Links, Broken Internal Links, Redirecting Links, Orphan Page Candidates, Images Analyzed, Image Issues. Charts: Link Issues by Type, Image Issues by Type, Internal Link Distribution. | |
| ON-LI-02 | P1 | `/menu → /old-page` = broken link; `cake.jpg` = missing alt. | Both listed. | |
| ON-LI-03 | P2 | Click a chart bar ("Show these issues in the table below"). | The table filters to that type. | |
| ON-LI-04 | P1 | Issue → **View details**. | Detection rule, evidence, **Recommended remediation**, Issue history. | |
| ON-LI-05 | P1 | **Create Fix Task** (opens this rule in Fix Center). | The Fix Center rule page opens. | |
| ON-LI-06 | P2 | "Fixed" status. | It is set automatically after a passed verification, not by hand. | |

### 6.8 Sitemaps `/on-page-seo/sitemaps`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-SM-01 | P1 | Open. | **Sitemap Summary** cards: Sitemaps Found, Sitemap Files, Sitemap Index, URLs in Sitemaps, Valid URLs, Errors, Warnings, Matched with Crawl, Not Crawled. | |
| ON-SM-02 | P1 | **URL Comparison (Sitemap vs Crawl)**. | `/old-page` is in the sitemap but returns 404. | |
| ON-SM-03 | P1 | Sitemap file → **View detail**. | Nested sitemaps, URL list, source XML (or "Source XML is not available"). | |
| ON-SM-04 | P1 | Top sitemap issue → **View details** → **Ignore (This Run)**. | Ignored for this audit only; it is back after the next crawl if still true. | |
| ON-SM-05 | P2 | CSV export button. | Disabled with the tooltip "CSV export is not available yet". | |
| ON-SM-06 | P2 | Website with no sitemap. | A clear empty state, not an error. | |

### 6.9 Structured Data `/on-page-seo/structured-data`

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-SD-01 | P1 | Open. | Cards: Pages Analyzed, Pages with Structured Data, Total Entities, Valid / Warning / Invalid Entities, Schema Types. Charts: Pages With and Without Structured Data, Schema Types, Validation Sources. | |
| ON-SD-02 | P1 | `/products` Product entity → Invalid (missing `name`). | Listed. | |
| ON-SD-03 | P1 | **View entities** → entity detail. | **Property validation** table (Property, Value, Status, Message), **JSON (formatted)**, **Original source**, **Copy JSON** works. | |
| ON-SD-04 | P1 | Issue detail → **Create Fix Task** / **Ignore This Run** / **Reopen**. | Each works; Issue history updates. | |
| ON-SD-05 | P2 | Page with no structured data. | Counted in "Without structured data". | |

### 6.10 Keyword Mapping `/on-page-seo/keyword-mapping`

Page title: **Keyword Mapping & Cannibalization**.
**Example mapping:** Page `/cakes`, Primary keyword `chocolate cake delivery`, Secondary `birthday cake, custom cake`, Search intent `Transactional`, Notes `Main money page`.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-KM-01 | P1 | Open. | Cards: Pages Analyzed, Pages Mapped, Total Keywords, Primary Keywords, Secondary Keywords, Cannibalization Candidates. Charts: Mapping Status (Pages), Cannibalization by Intent. | |
| ON-KM-02 | P1 | Row `/cakes` → **Edit mapping** → enter the example → Save. | Saved; the row shows the keywords after F5. | |
| ON-KM-03 | P1 | Negative: empty primary keyword; duplicate primary keyword already used on another page. | Validation / warning. | |
| ON-KM-04 | P1 | Map `/cakes-2` with the same primary keyword. | A cannibalization candidate appears. | |
| ON-KM-05 | P1 | Candidate → **View details**. | **Competing Pages**, **Content Comparison (Key Sections)**, similarity %, **Recommended actions**, **Quick Actions**. | |
| ON-KM-06 | P2 | **Import CSV** with `page_url,primary_keyword,secondary_keywords` rows. | The rows are imported; bad rows are reported. | |
| ON-KM-07 | P2 | **Remove mapping** → **Remove this keyword mapping?** → confirm. | The mapping is removed. | |

### 6.11 Recommendations `/on-page-seo/recommendations`

Page title: **Page Optimization Recommendations**. Inner tabs: **Overview · Recommendations · AI Assistant · Versions & History · AI Usage · Settings**.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-RC-01 | P1 | **Generate Recommendations** → **Generate recommendations?** → confirm. | Recommendations are created from the latest audit. | |
| ON-RC-02 | P1 | **Overview** tab. | Total Recommendations, By Priority, Recommendations by Type (TitleMeta, HeadingOutline, ContentBrief, FaqIdeas, InternalLinks, Other). | |
| ON-RC-03 | P1 | **Recommendations** tab: search `about`; filters Type / Priority / Status (Pending, In Review, Approved, Dismissed, Completed) / Source (Rule, AI, Rule+AI) / date. | The list filters; pagination works. | |
| ON-RC-04 | P1 | Row → **View details**. | Explanation, Expected impact, current vs suggested value, Activity history. | |
| ON-RC-05 | P1 | **Approve** → **Approve this recommendation?** → confirm. Another → **Dismiss**. | The status changes; it is logged in history. | |
| ON-RC-06 | P1 | Tick 3 rows → **Approve Selected** / **Dismiss Selected** / **Change Priority** / **Change Status**. | The bulk action applies; a "not updated" list is shown for any row that failed. | |
| ON-RC-07 | P1 | **Create Recommendation** → the form has tabs **Basic Information · Evidence · Related Issues · AI Suggestion (Optional) · Review · Versions**. Use **Next Tab** / **Previous Tab**. Example: Page URL `/about`, Type TitleMeta, Priority High, Title `About Acme Bakery — Fresh Cakes Since 1998`. | Saved; it appears in the list. **Cancel** with changes → **Discard unsaved changes?**. | |
| ON-RC-08 | P2 | **AI Assistant** tab: Page URL `/about`, Generation type Title/Meta, Tone Friendly, Length Short, Target keywords `bakery`, → **Generate suggestion** → **Copy suggestion**. | A suggestion preview appears; credits are used. | |
| ON-RC-09 | P2 | **Versions & History**: **Compare versions**. | Changed fields are highlighted. | |
| ON-RC-10 | P2 | **AI Usage** tab. | Credits used, usage by feature, history with pagination. | |
| ON-RC-11 | P2 | **Settings** tab: Enable rule-based / AI-assisted, Default priority, Default status, Max AI usage per day, Temperature `0.4` (try `2` → error). | Valid values save; invalid ones are rejected. | |
| ON-RC-12 | P2 | Free plan → AI Assistant. | 402 upgrade message if AI is not in the plan. | |

### 6.12 Page Performance `/on-page-seo/performance`

Page title: **Page Performance & Core Web Vitals**. Inner tabs: **Overview · Pages · Core Web Vitals · Recommendations · Reports · Schedule · Settings**.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-PP-01 | P1 | Overview: start a performance audit (device Mobile). | Progress shows; afterwards: Performance Score, LCP, INP, CLS, score trend. | |
| ON-PP-02 | P1 | **Pages** tab: filter by device / status, sort by score. | The table works; row → page detail. | |
| ON-PP-03 | P1 | Page detail tabs **Overview · Metrics · Issues · Recommendations · History**. | Each loads; Before/After comparison is available via **Comparison**. | |
| ON-PP-04 | P1 | **Core Web Vitals** tab: Field vs Lab, LCP/INP/CLS trend, date range. | The charts redraw. | |
| ON-PP-05 | P1 | **Recommendations** tab: sub-tabs All / LCP / INP / CLS / Other (with counts). | It filters. | |
| ON-PP-06 | P1 | Create a **Fix Plan** from recommendations → open `/performance/fix-plans/{id}`. | Baseline score → Target, items, Implementation Guide, checklist, history. | |
| ON-PP-07 | P2 | Fix plan item → change status → Notes → save. | It is saved in Implementation History. | |
| ON-PP-08 | P3 | **Reports / Schedule / Settings** tabs with `VITE_PERF_*_ENABLED=false`. | A "not available yet" message; no 404 in Network. | |

### 6.13 Audit Monitoring `/on-page-seo/audit-monitoring` (+ history, lifecycle, schedules, notifications, retention)

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-AM-01 | P1 | Run at least **2 crawls** (fix one seeded defect between them, add one new defect). Open Audit Monitoring. | Cards: Total Audits, New Issues, Issues Resolved, Persistent Issues, Regressed Issues; **Current Issue Status**. | |
| ON-AM-02 | P1 | **View Audit History** → tabs **Audit Snapshots · Comparison History**; filters Date / Status / Type; **Clear all filters**. | Lists work. | |
| ON-AM-03 | P1 | Open a snapshot. | Audit summary, Overall Score, Category scores (Technical, Content, Performance, Accessibility), issues by severity/category, lifecycle activity. | |
| ON-AM-04 | P1 | **Compare Audits** → pick audit 1 vs audit 2 → compare. | Metric comparison table: Previous, Current, Difference; New/Resolved/Regressed lists match what you changed. | |
| ON-AM-05 | P1 | **View Issue Lifecycle** → filter by classification (New, Persistent, Resolved, Regressed) → **View Details** / **View History**. | Lifecycle timeline per issue. | |
| ON-AM-06 | P2 | Issue → **Update review status** → confirm. | The review status is saved and shown in the list. | |
| ON-AM-07 | P1 | **Schedule** → **Audit Schedules** → **Create Schedule**. Example: Name `Weekly Monday crawl`, Frequency Weekly, Day Monday, Time 09:00, Timezone Asia/Kolkata, Audit scope All pages → Save. | Listed with its next run time; **Edit** works; status filter works. | |
| ON-AM-08 | P1 | Negative: empty name; Weekly with no day; Selected pages with none chosen. | Errors. | |
| ON-AM-09 | P2 | **Notification Preferences**: toggle in-app/email; events Audit completed, Audit failed, Partially completed, New issues detected, Regressed issues detected, Issues resolved, Scheduled run notices, Weekly performance summary → Save → **Notification History**. | Saved; a new crawl creates matching notifications. | |
| ON-AM-10 | P2 | **Audit Retention & Cleanup**: Audit retention (days) `90`, Detailed page data `30`, Comparison history `180`, Automatic cleanup ON → **Save retention changes?** → confirm. Invalid `0` / `-1`. | Valid values save; invalid ones show an error. **Cleanup Status** / **Cleanup History** pages open. | |

### 6.14 Reports `/on-page-seo/reports`

**Example report:** Report name `Acme – Nov audit`, Report type Full, Audit run = latest, sections all, Format PDF.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-RP-01 | P1 | **Create Report** → fill in the example → submit. | Report generation progress (estimated time) → Completed. | |
| ON-RP-02 | P1 | Open the report. | On-Page SEO score, Section scores, Category summary, Findings (Critical/High/Medium/Low), Key recommendations, Audit limitations. | |
| ON-RP-03 | P1 | **Export report** → choose format → **Export Queue & History** (`/reports/exports`). | Export completes → **Download** gives a file that opens. | |
| ON-RP-04 | P2 | **Share** → Teammate emails `admin.r1@yourcompany.com`, Message → send. Invalid email → error. | The email is received. | |
| ON-RP-05 | P2 | Delete an export → confirm. | Removed from history. | |
| ON-RP-06 | P2 | Severity/category filters (optional) when creating. | The report contains only the filtered findings. | |

### 6.15 Website changes (CMS) `/on-page-seo/cms`

> Test only if the backend has CMS enabled; otherwise check that each page shows "not available".

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-CMS-01 | P2 | **Connect CMS** → steps: CMS Provider, Connection Name, CMS Website Identifier, Authentication Method → **Test** → **Save Connection**. | The connection appears in **CMS Connections**; status Connected. | |
| ON-CMS-02 | P2 | Connection → **Disable** / **Enable** / **Disconnect** (confirm). | Status changes. | |
| ON-CMS-03 | P2 | **SEO Recommendations — Apply Changes**: select approved items → **Preview Changes**. | Current Value vs Proposed Value shown. | |
| ON-CMS-04 | P2 | **Continue to Approval** → **Confirm Publish to CMS**. | Publishing Progress → Results: Successfully Applied / Failed / Partially Applied. | |
| ON-CMS-05 | P2 | Results → **Request Rollback** → confirm. | Rollback result shown; Previous Value restored. | |
| ON-CMS-06 | P2 | **CMS Change Audit Log**. | Every action is logged with Requested By and time. | |

### 6.16 Settings `/on-page-seo/settings`

Settings sections: **Crawl Scope · Crawl Schedule · Notifications · Advanced Settings**.

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| ON-ST-01 | P1 | **Crawl Scope**: Crawl source (Website URL / XML Sitemap / Existing discovered URLs) → Save. | Saved; the next crawl uses it. | |
| ON-ST-02 | P1 | **Crawl Schedule**: Frequency Weekly, Day of week Monday, Time 09:00 AM, Timezone = Website timezone → Save. "Not scheduled" option. | Saved; matches Audit Schedules. | |
| ON-ST-03 | P1 | **Notifications**: Crawl completed / failed / partially completed / Plan page limit reached; **Email crawl report** → After a manual crawl / After a scheduled crawl; **Add recipient email** `admin.r1@yourcompany.com` → **Add recipient**. Invalid email → error. | Saved; a report email arrives after the next crawl. | |
| ON-ST-04 | P2 | **Advanced Settings** → Execution behaviour: Retry failed pages, Retry attempts `2`, Delay (seconds) `5`, Skip unchanged pages, Stop at plan page limit, Avoid overlapping scheduled jobs. **Choose modules to run automatically** (Run automatically after each crawl). | Saved; invalid numbers are rejected. | |
| ON-ST-05 | P2 | Change settings while a crawl runs. | A notice plus a **View active crawl** link. | |

---

## 7. Shared modules used by On-Page SEO

### 7.1 SEO issues `/seo` (and `/seo/classic`)
| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| SEO-01 | P1 | Select Website 1. | Issue list matches the On-Page counts; filters and pagination work. | |
| SEO-02 | P2 | `/seo/classic`. | The old view loads (or redirects) without errors. | |

### 7.2 Accessibility `/accessibility`
| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| A11Y-01 | P1 | Open for Website 1 → findings → finding detail (`/websites/{id}/accessibility/issues/{findingId}`). | Rule, element, help, affected pages. | |
| A11Y-02 | P2 | **Pages** view. | Per-page counts. | |

### 7.3 Problems `/problems`
| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| PRB-01 | P1 | Open. | The sidebar badge = New + Regressed count. | |
| PRB-02 | P1 | Problem → detail → **Fix** page (`/problems/{source}/{id}/fix`). | Fix guidance shown. | |

### 7.4 Fix Center `/fix-center` and verification
| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| FIX-01 | P1 | Open the tasks created in ON-CQ-04 / ON-LI-05. | Listed with their rule. | |
| FIX-02 | P1 | Fix the issue on the site → **Verify fix**. | Verification progress → result **Passed** → "Verified fixed" chip; the On-Page issue becomes Fixed. | |
| FIX-03 | P1 | Verify without fixing. | **Failed** with Before/After status. | |
| FIX-04 | P2 | Mark fixed without verification where verification is required. | 409 message "verification required". | |

### 7.5 History `/history` and Weekly Reports `/reports`
| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| HIS-01 | P2 | Open History. | Baseline vs regressions per crawl. | |
| REP-01 | P2 | Open Weekly Reports. | List of weekly reports; open one. | |

## 8. Account

| ID | Pri | Step | Expected | Result |
|---|---|---|---|---|
| MEM-01 | P1 | **Members** → Add a member: Email `admin.r1@yourcompany.com`, Role Admin → **Add member**. Repeat for the Member role. | Listed in **Team members**. | |
| MEM-02 | P1 | Log in as User C (Member). | Member cannot add/remove members or change roles (controls hidden or blocked). | |
| MEM-03 | P2 | Owner removes User C. | User C loses access to the workspace. | |
| BIL-01 | P1 | **Billing** (`/billing`, `/settings/billing`). | Current plan, **Plan allowances**, **Usage this period** (pages crawled, websites). | |
| BIL-02 | P2 | Change plan → **Cancel plan** → **Resume plan**. | The status updates each time. | |
| NOT-01 | P2 | `/settings/notifications`. | Toggles save. | |
| PRO-01 | P2 | `/settings/profile`: change name. | Saved; shown in the user menu. | |
| PWD-01 | P1 | **Change password**: wrong current password → error; valid change → can log in with the new password. | Correct. | |

## 9. Role and permission matrix (run with User A / B / C)

| Action | Owner | Admin | Member | Result |
|---|---|---|---|---|
| Add / verify / archive website | ✔ | ✔ | expected ✘ or read-only | |
| Start / cancel crawl | ✔ | ✔ | check business rule | |
| Edit crawl config / On-Page settings | ✔ | ✔ | check | |
| Approve / dismiss recommendations | ✔ | ✔ | check | |
| Manage members | ✔ | ✔ (not Owner) | ✘ | |
| Billing | ✔ | check | ✘ | |

## 10. Error and edge cases (P1 for launch)

| ID | Step | Expected | Result |
|---|---|---|---|
| ERR-01 | Stop the backend while on any On-Page tab, then click around. | Friendly error + Retry; no blank screen. | |
| ERR-02 | Throttle Network to "Slow 3G" and open Overview. | Loading states; no duplicated requests. | |
| ERR-03 | Plan limit reached (402). | Upgrade message with feature / limit / used + **View plans**. | |
| ERR-04 | 429 (click Start Crawl/Generate repeatedly). | "Too many requests, try again" message. | |
| ERR-05 | 422 validation from the server (e.g. bad URL sent from the console). | Field error shown as one message. | |
| ERR-06 | `/server-error` and `/maintenance`. | Branded pages. | |
| ERR-07 | Open an invalid ID, e.g. `/on-page-seo/page-facts/00000000-0000-0000-0000-000000000000`. | A "not found" message inside the page. | |

## 11. Accessibility and UX (P2)

| ID | Step | Expected | Result |
|---|---|---|---|
| UX-01 | Use the On-Page tab bar with the keyboard only. | All tabs reachable; visible focus. | |
| UX-02 | Every chart has an alternative data table / aria-label. | Yes. | |
| UX-03 | Dialogs trap focus; Esc closes; focus returns to the opening button. | Yes. | |
| UX-04 | Toasts/progress are announced (aria-live). | Screen reader reads them. | |
| UX-05 | Zoom the browser to 200%. | Usable; no clipped text. | |

## 12. Cross-browser / device (P2)

| Flow | Chrome | Edge | Firefox | Safari / iOS | Android Chrome |
|---|---|---|---|---|---|
| Login → Overview → Start Crawl → results | | | | | |
| Recommendations approve | | | | | |
| Create + download report | | | | | |

## 13. Release 1 stabilisation checklist (with real users)

Before starting Release 2:

- [ ] All P1 cases pass on staging and on production.
- [ ] 5–10 pilot users have each run at least 3 crawls on their own sites.
- [ ] No Critical/High defects open for 2 consecutive weeks.
- [ ] Scheduled crawls ran on time for 2 weeks (check Crawl History).
- [ ] Notification/report emails were delivered (no spam-folder issues).
- [ ] Plan limits and upgrade messages were checked on a Free account.
- [ ] Support/Help articles for On-Page are published; pilot feedback has been logged and triaged.
- [ ] Error rate and crawl failure rate are tracked and acceptable (team to set the threshold).

## 14. Release 2 — Off-Page SEO (preview / smoke only during Release 1)

During Release 1, only check that Off-Page pages **open without errors** and do not break On-Page. Full step-by-step cases are in `MANUAL-TEST-PLAN.md` §7.

| ID | Area | Route | Smoke check | Result |
|---|---|---|---|---|
| OFF-01 | Off-Page home tabs: Overview, Backlinks, Configuration, Websites, Access, Activity | `/off-page-seo` | Each tab loads | |
| OFF-02 | Discovery | `/off-page-seo/discovery` | Overview, New run, Runs, Domains, Pages, Sources load | |
| OFF-03 | Backlinks | `/off-page-seo/backlinks/list` | List, Extract, Checks, Monitoring load | |
| OFF-04 | Monitoring | `/off-page-seo/monitoring` | Alerts, Backlinks, History, Schedules, Settings | |
| OFF-05 | Competitor Intelligence | `/off-page-seo/competitor-intelligence` | Competitors, Comparison, Link gaps | |
| OFF-06 | Quality | `/off-page-seo/quality` | Backlinks, Rules, History | |
| OFF-07 | Strategy | `/off-page-seo/strategy` | List, Generate, Action plan | |
| OFF-08 | Opportunities | `/off-page-seo/opportunities` | List, Discover, Duplicates | |
| OFF-09 | Outreach | `/off-page-seo/outreach` | Prospects, Campaigns, Templates, Compliance | |
| OFF-10 | Content | `/off-page-seo/content` | Library, Create, Review, Publish | |
| OFF-11 | Campaigns | `/off-page-seo/campaigns` | List, New, Approvals | |
| OFF-12 | ROI | `/off-page-seo/roi` | Overview, Attribution, Reports | |
| OFF-13 | AI Growth Manager | `/off-page-seo/growth-manager` | Agents, Tasks, Workflows, Executions, Approvals | |

> Decision for the product team (not decided by this script): during Release 1, should **Off-Page SEO** and **AI & Automation** be hidden from the sidebar, or shown as "Coming soon"? Today they are visible in `components/navLinks.ts`.

## 15. Defect log

| # | Case ID | Page / URL | Steps to reproduce | Expected | Actual | Severity (Critical/High/Medium/Low) | Screenshot | Status |
|---|---|---|---|---|---|---|---|---|
| 1 | | | | | | | | |
| 2 | | | | | | | | |

## 16. Sign-off

| Role | Name | Date | Result (Go / No-go) |
|---|---|---|---|
| QA lead | | | |
| Product owner | | | |
| Engineering lead | | | |
