# SpocOrbit — User Manual: On-Page SEO (Release 1)

> **Who this is for:** website owners, SEO staff and testers who use SpocOrbit to check and improve the on-page SEO of their own websites.
> **Diagrams** use Mermaid. They render on GitHub/GitLab, and in VS Code with the "Markdown Preview Mermaid Support" extension.
> **Testing:** each stage below has a worked example. The matching test cases are in [../ONPAGE-RELEASE-1-MANUAL-TEST.md](../ONPAGE-RELEASE-1-MANUAL-TEST.md) (case IDs are shown as `[ON-xx-nn]`).

---

## Contents

1. [Release plan](#1-release-plan)
2. [The big picture: how On-Page SEO works](#2-the-big-picture)
3. [The example used in this manual](#3-the-example-used-in-this-manual)
4. [Stage 1 — Sign up and create a workspace](#stage-1--sign-up-and-create-a-workspace)
5. [Stage 2 — Add your website and prove ownership](#stage-2--add-your-website-and-prove-ownership)
6. [Stage 3 — Configure and run a crawl](#stage-3--configure-and-run-a-crawl)
7. [Stage 4 — Read the results, module by module](#stage-4--read-the-results-module-by-module)
8. [Stage 5 — Plan fixes: Keyword Mapping and Recommendations](#stage-5--plan-fixes)
9. [Stage 6 — Page Performance and Core Web Vitals](#stage-6--page-performance)
10. [Stage 7 — Fix, verify, re-crawl](#stage-7--fix-verify-re-crawl)
11. [Stage 8 — Monitor over time](#stage-8--monitor-over-time)
12. [Stage 9 — Reports and sharing](#stage-9--reports-and-sharing)
13. [Stage 10 — Publish changes to your CMS (optional)](#stage-10--publish-changes-to-your-cms)
14. [Stage 11 — Settings](#stage-11--settings)
15. [Team, plans and limits](#team-plans-and-limits)
16. [Common messages and what to do](#common-messages-and-what-to-do)
17. [Coming next: Off-Page SEO (Release 2)](#coming-next-off-page-seo-release-2)
18. [Glossary](#glossary)

---

## 1. Release plan

```mermaid
timeline
    title SpocOrbit release plan
    Release 1 - On-Page SEO : Sign-up and workspaces : Website verification : Crawl and 16 analysis tabs : Recommendations, Reports, Monitoring
    Stabilise with real users : Pilot users crawl their own sites : Fix defects : Watch schedules and emails for 2 weeks
    Release 2 - Off-Page SEO : Backlinks and Discovery : Competitor Intelligence : Outreach and Campaigns : ROI and AI Growth Manager
```

Release 1 contains everything you need to find and fix problems **on your own pages**. Off-Page SEO (links from other websites) follows once Release 1 has been stable with real users.

---

## 2. The big picture

```mermaid
flowchart LR
    A[Sign up<br/>+ Workspace] --> B[Add website]
    B --> C{Ownership<br/>verified?}
    C -- No --> C1[Add meta tag<br/>to home page] --> C
    C -- Yes --> D[Configure crawl]
    D --> E[Run crawl / audit]
    E --> F[Page Facts<br/>extracted]
    F --> G[Analysis modules]
    G --> G1[Technical SEO]
    G --> G2[Metadata & Headings]
    G --> G3[Content Quality]
    G --> G4[Links & Images]
    G --> G5[Sitemaps]
    G --> G6[Structured Data]
    G --> G7[Keyword Mapping]
    G1 & G2 & G3 & G4 & G5 & G6 & G7 --> H[Recommendations]
    H --> I[Fix Center<br/>fix + verify]
    I --> J[Re-crawl]
    J --> K[Audit Monitoring<br/>New / Resolved / Regressed]
    K --> L[Reports & sharing]
    H -.optional.-> M[Publish to CMS]
```

**Where to find it:** Sidebar → **Monitoring → On-Page SEO**. Every On-Page screen has the same tab bar:

```mermaid
flowchart LR
    T1[Overview] --> T2[Crawl & Discovery] --> T3[Page Facts] --> T4[Technical SEO<br/>& Indexability] --> T5[Metadata<br/>& Headings] --> T6[Content Quality] --> T7[Links & Images] --> T8[Sitemaps]
    T8 --> T9[Structured Data] --> T10[Keyword Mapping] --> T11[Recommendations] --> T12[Page Performance] --> T13[Audit Monitoring] --> T14[Reports] --> T15[Website changes] --> T16[Settings]
```

The tabs follow the order of the work: **crawl → inspect → analyse → plan → measure → monitor → report → publish → configure**.

---

## 3. The example used in this manual

The whole manual follows one example website so that each stage has concrete values.

| Item | Example value |
|---|---|
| User | Asha Test, `owner.r1@yourcompany.com` |
| Workspace | `Acme Test Workspace` |
| Website | `Acme Bakery (Staging)`, `https://staging.acme-bakery.com` |
| Pages | ~40 pages: `/`, `/about`, `/contact`, `/menu`, `/products`, `/cakes`, `/cakes-2`, `/thin`, `/private`, … |

Known problems planted on the site (so you know what SpocOrbit should find):

| Page | Problem | Found in tab |
|---|---|---|
| `/about` | No `<title>` | Metadata & Headings |
| `/contact` | Two `<h1>` | Metadata & Headings |
| `/products` | Image without `alt`; Product JSON-LD with no `name` | Links & Images; Structured Data |
| `/menu` | Link to `/old-page` (404) | Links & Images |
| `/thin` | 40 words only | Content Quality |
| `/cakes` + `/cakes-2` | Same text, same keyword | Content Quality; Keyword Mapping |
| `/private` | `noindex` | Technical SEO & Indexability |
| `sitemap.xml` | Lists `/old-page` | Sitemaps |

---

## Stage 1 — Sign up and create a workspace

```mermaid
sequenceDiagram
    actor U as You
    participant S as SpocOrbit
    participant M as Your mailbox
    U->>S: /register (name, company, email, password)
    S->>M: Verification email
    U->>M: Click link
    M->>S: /verify-email
    S-->>U: "Email verified" → Sign in
    U->>S: /login
    S-->>U: Create a workspace
    U->>S: Workspace name
    S-->>U: Dashboard
```

**Steps**
1. Open the site and click **Sign Up Free**.
2. Fill in **Full Name**, **Company / Organization**, **Work Email** and **Password**, then submit.
3. Open the email and click the verification link. If no email arrives, use **Resend verification**.
4. Sign in at `/login`.
5. Enter a **Workspace name** and create it. A workspace holds your websites, team and plan.

**Example:** `Asha Test` · `Acme Bakery` · `owner.r1@yourcompany.com` · `Test@12345` → workspace `Acme Test Workspace`.
**Result:** you land on the **Dashboard**, which is empty until a website is added. `[AUTH-01…13, WS-01…03]`

> Tip: if you belong to more than one workspace, use the **Workspace selector** in the top bar. Every page shows data for the selected workspace only.

---

## Stage 2 — Add your website and prove ownership

SpocOrbit crawls only websites that you have **proved you own**. This protects other people's sites.

```mermaid
stateDiagram-v2
    [*] --> Unverified: Add website
    Unverified --> CodeIssued: Get verification code
    CodeIssued --> Verified: Meta tag found → Verify now
    CodeIssued --> Failed: Tag missing / wrong
    Failed --> Verified: Fix tag → Verify now
    Verified --> CanCrawl: Start Crawl enabled
    Verified --> Archived: Archive
```

**Steps**
1. Sidebar → **Websites**.
2. Enter a **Name** and **URL** (must start with `https://` or `http://`) and click **Add**.
3. In the row, click **Verify**, then **Get verification code**.
4. Click **Copy**. Paste the meta tag inside `<head>` on your **home page** and publish your site.
5. Click **Verify now**. The status changes to **Verified**.

**Example**

```html
<!-- in https://staging.acme-bakery.com/ -->
<head>
  <meta name="spocorbit-site-verification" content="(the code SpocOrbit shows you)">
</head>
```

*(Copy the exact tag that SpocOrbit shows. The tag name above is only an illustration.)*

**Result:** the row shows **Verified**. On On-Page SEO → Overview, **Start Crawl** is enabled. An unverified website shows a **Verify this website** link instead. `[WEB-01…12, ON-OV-03]`

---

## Stage 3 — Configure and run a crawl

**Tab:** On-Page SEO → **Crawl & Discovery** (title: *Crawl Orchestration & Safe URL Discovery*).

```mermaid
flowchart TB
    subgraph Config[Crawl Configuration]
      S[Seed URLs]:::f
      MP[Max Pages]:::f
      MD[Max Depth]:::f
      C[Concurrency]:::f
      R[Rate limit / host]:::f
      TL[Time limit]:::f
      PS[Max page size]:::f
      SRC[Source: Homepage / Sitemap]:::f
    end
    subgraph Safety[Crawl Policy & Safety — always on]
      R1[Respect robots.txt]
      R2[Follow redirects]
      R3[Block private & reserved IPs]
      R4[Prevent SSRF & DNS rebinding]
    end
    Config --> Q[Queued] --> RUN[Running] --> DONE{Finished}
    Safety --> RUN
    DONE --> OK[Completed]
    DONE --> PART[Partially completed<br/>e.g. plan page limit]
    DONE --> FAIL[Failed]
    RUN -- Cancel audit --> CAN[Cancelled]
    classDef f fill:#eef,stroke:#88a
```

**Steps**
1. **Crawl Configuration** → **Edit**, set the values, then **Save**.
2. Click **Start Audit** (or **Start Crawl** on Overview), then **Start crawl** in the *Start a crawl?* dialog.
3. Watch **Crawl Progress** and **Pages in this crawl**. Click **Refresh** at any time.
4. To stop: **Cancel audit**, then **Cancel Audit**. Choose **Keep running** to continue.
5. Past runs: **View crawl history**.

**Example configuration (small, safe first crawl)**

| Field | Value | Why |
|---|---|---|
| Seed URLs | `https://staging.acme-bakery.com/` | Start at the home page |
| Max Pages | `50` | Enough for a 40-page site |
| Max Depth | `3` | Home → section → page |
| Concurrency (threads) | `2` | Gentle on the server |
| Rate Limit per host | `1` req/sec | Avoids overloading staging |
| Time Limit | `10` minutes | Stops runaway crawls |
| Max Page Size | `5` MB | Skips huge files |
| Crawl Source | Homepage | Or Sitemap if you trust it |

**Expected result:** about 40 discovered, about 40 fetched, a few errors/warnings. If you pick more pages than your plan allows, they are listed under **Skipped (plan limit)**. `[ON-CD-01…13]`

> Only one crawl per website runs at a time. If you click Start again, SpocOrbit keeps the crawl that is already running.

---

## Stage 4 — Read the results, module by module

```mermaid
flowchart LR
    Crawl[Crawl result] --> PF[Page Facts<br/>raw data per page]
    PF --> TS[Technical SEO]
    PF --> MH[Metadata & Headings]
    PF --> CQ[Content Quality]
    PF --> LI[Links & Images]
    PF --> SD[Structured Data]
    Crawl --> SM[Sitemaps]
    TS & MH & CQ & LI & SM & SD --> Issues[(Issues<br/>severity · status · history)]
    Issues --> OV[Overview cards & charts]
    Issues --> FC[Fix Center]
```

Every analysis tab works the same way:

```mermaid
flowchart LR
    A[Pick Audit Run] --> B[Summary cards] --> C[Charts<br/>click a bar to filter] --> D[Issue table<br/>filters + pagination] --> E[Issue detail<br/>evidence · rule · fix advice · history] --> F{Action}
    F --> F1[Create Fix Task]
    F --> F2[Ignore this run / Ignore rule]
    F --> F3[Mark as fixed / Reopen]
```

Issue life cycle used across all modules:

```mermaid
stateDiagram-v2
    [*] --> Open: Detected by a crawl
    Open --> Ignored: Ignore (this run)
    Open --> FixTask: Create Fix Task
    FixTask --> Fixed: Verification passed
    Open --> Fixed: Mark as fixed
    Fixed --> Open: Reopen / found again (Regressed)
    Ignored --> Open: Next crawl (still present)
    Fixed --> [*]
```

### 4.1 Overview
**What you see:** last crawl time, Crawl Progress, **Severity summary** (Errors / Warnings / Info), **Top On-Page SEO Issues**, **Top Pages with Issues**, **URL Status**, **Indexability Summary**, **Audit History Trend** (Last 6/10/30 audits).
**Example:** after the first Acme crawl, Top Issues lists *Missing title (1)*, *Multiple H1 (1)*, *Image missing alt (1)*, *Broken internal link (1)*. `[ON-OV-01…10]`

### 4.2 Page Facts — "what did the crawler actually read?"
**What you see:** Extraction Coverage (Pages Extracted, HTML, Successful, Partial, Failed, Skipped), then a page table with Title, Meta Description, H1 Count, Word Count, Links (Int/Ext), Images and Issues.
**Example:** filter **Has Issues** and search `about`. The `/about` row shows *Title: —*, H1 Count 1, Word Count 320. **View details** shows the headings, links, images, structured data and response headers for that page.
**Use it when** a result in another tab looks wrong. It shows the raw facts behind every finding. `[ON-PF-01…06]`

### 4.3 Technical SEO & Indexability — "can search engines index my pages?"
**What you see:** Pages Analyzed, Rules Evaluated, Errors/Warnings/Info, **Indexability Score**; charts by category and severity; the **Rules** list with code, severity and version.
**Example:** `/private` shows as **Not indexable — robots noindex**. If that is intentional (a private page), ignore it. If not, remove the `noindex` tag. `[ON-TS-01…05]`

### 4.4 Metadata & Headings — "are titles, descriptions and H1s right?"
**What you see:** Pages with Title / Meta Description / H1; **Heading Structure Summary** (Proper single H1, Missing H1, Multiple H1); an issue table.
**Example**

| Page | Finding | Fix |
|---|---|---|
| `/about` | Missing title | `<title>About Acme Bakery — Fresh Cakes Since 1998</title>` |
| `/contact` | Multiple H1 | Keep one `<h1>Contact Acme Bakery</h1>` and change the other to `<h2>` |

`[ON-MH-01…05]`

### 4.5 Content Quality — "is my content thin or duplicated?"
**What you see:** Content Quality Score, Thin Content Pages, Pages with Main Content, Pages with Target Context, Similarity Candidates.
**Example:** `/thin` (40 words) is flagged as thin. `/cakes` and `/cakes-2` are flagged as similar: the detail view shows *Primary Page (excerpt)* next to *Similar Page (excerpt)*. Action: merge them, or rewrite `/cakes-2` → **Create Fix Task**. `[ON-CQ-01…06]`

### 4.6 Links & Images — "broken links, redirects, orphans, missing alt text"
**What you see:** Internal Links, Broken Internal Links, Redirecting Links, Orphan Page Candidates, Images Analyzed, Image Issues.
**Example:** `/menu → /old-page` = **Broken internal link (404)**. Fix: link to `/menu/specials` instead. `cake.jpg` on `/products` = **Missing alt**. Fix: `alt="Chocolate birthday cake with strawberries"`. `[ON-LI-01…06]`

> "Fixed" is set **automatically** after Fix Center verification passes. This stops people marking an issue fixed when it isn't.

### 4.7 Sitemaps — "does my sitemap match reality?"
**What you see:** Sitemaps Found, Sitemap Index, URLs in Sitemaps, Valid URLs, Errors/Warnings, **Matched with Crawl**, **Not Crawled**; the **URL Comparison (Sitemap vs Crawl)** table.
**Example:** `/old-page` is in `sitemap.xml` but returns 404. Fix: remove it from the sitemap. **Ignore (This Run)** hides it for this audit only. CSV export is not available yet. `[ON-SM-01…06]`

### 4.8 Structured Data — "is my schema.org markup valid?"
**What you see:** Pages with/without structured data, entities (Valid / Warning / Invalid), schema types, validation sources.
**Example:** the Product entity on `/products` is **Invalid — required property `name` missing**. The entity detail shows the property table, the formatted JSON and the original source. Fixed version:

```json
{ "@context": "https://schema.org", "@type": "Product",
  "name": "Chocolate Birthday Cake", "offers": { "@type": "Offer", "price": "29.00", "priceCurrency": "USD" } }
```

`[ON-SD-01…05]`

---

## Stage 5 — Plan fixes

### 5.1 Keyword Mapping & Cannibalization
Give each important page **one primary keyword**. SpocOrbit then warns you when two pages compete for the same keyword (cannibalization).

```mermaid
flowchart LR
    P1["/cakes<br/>primary: chocolate cake delivery"] --> K((same keyword))
    P2["/cakes-2<br/>primary: chocolate cake delivery"] --> K
    K --> C[Cannibalization candidate<br/>similarity %, intent]
    C --> A1[Merge pages]
    C --> A2[Re-target /cakes-2<br/>e.g. 'vegan chocolate cake']
    C --> A3[Create Fix Task]
```

**Steps:** row → **Edit mapping** → Primary keyword, Secondary keywords, Search intent, Mapping notes → Save. For many pages at once, use **Import CSV**:

```csv
page_url,primary_keyword,secondary_keywords
/cakes,chocolate cake delivery,"birthday cake;custom cake"
/about,acme bakery history,family bakery
```

`[ON-KM-01…07]`

### 5.2 Recommendations
Inner tabs: **Overview · Recommendations · AI Assistant · Versions & History · AI Usage · Settings**.

```mermaid
stateDiagram-v2
    [*] --> Pending: Generate / Create
    Pending --> InReview
    InReview --> Approved: Approve
    Pending --> Approved: Approve
    Pending --> Dismissed: Dismiss
    InReview --> Dismissed
    Approved --> Completed: Fixed + verified
    Approved --> PublishedToCMS: Website changes (optional)
```

**Steps**
1. **Generate Recommendations**, then confirm. SpocOrbit creates suggestions from the latest audit (Source: Rule, AI or Rule + AI).
2. **Recommendations** tab: filter by Type (TitleMeta, HeadingOutline, ContentBrief, FaqIdeas, InternalLinks, Other), Priority or Status.
3. Open one to see the Explanation, Expected impact and the current vs suggested value. Then **Approve** or **Dismiss**.
4. Bulk: tick rows, then **Approve Selected** / **Dismiss Selected** / **Change Priority** / **Change Status**.
5. To write one yourself: **Create Recommendation**. The form has tabs *Basic Information → Evidence → Related Issues → AI Suggestion (Optional) → Review → Versions*.
6. **AI Assistant:** Page URL, Generation type, Tone, Length, Target keywords → **Generate suggestion** → **Copy suggestion**. This uses AI credits (see **AI Usage**).

**Example**

| Field | Value |
|---|---|
| Page | `/about` |
| Type | TitleMeta |
| Priority | High |
| Current title | *(none)* |
| Suggested title | `About Acme Bakery — Fresh Cakes Since 1998` |
| Suggested meta description | `Family-run bakery in Pune baking fresh cakes daily since 1998. Order online for same-day delivery.` |

`[ON-RC-01…12]`

---

## Stage 6 — Page Performance

Inner tabs: **Overview · Pages · Core Web Vitals · Recommendations · Reports · Schedule · Settings**.

```mermaid
flowchart LR
    A[Run performance audit<br/>Mobile / Desktop] --> B[Score + LCP · INP · CLS]
    B --> C[Pages tab<br/>worst pages first]
    C --> D[Page detail<br/>Overview · Metrics · Issues · Recommendations · History]
    D --> E[Fix Plan<br/>baseline → target]
    E --> F[Implementation guide + checklist]
    F --> G[Re-audit → Before/After comparison]
```

| Metric | Meaning | Good |
|---|---|---|
| **LCP** (Largest Contentful Paint) | How fast the main content appears | ≤ 2.5 s |
| **INP** (Interaction to Next Paint) | How fast the page reacts to a click/tap | ≤ 200 ms |
| **CLS** (Cumulative Layout Shift) | How much the layout jumps while loading | ≤ 0.1 |

**Example:** `/products` on Mobile: score 54, LCP 4.1 s (the hero image is 2.3 MB). The Recommendation tab **LCP** says "compress/resize the hero image, use WebP". Create a **Fix Plan** with baseline 54 and target 80. After the fix, re-audit: LCP 2.2 s, score 81. Check **Comparison** for the before/after view. `[ON-PP-01…08]`

> **Reports**, **Schedule** and **Settings** in this tab show "not available yet" until the backend supports them.

---

## Stage 7 — Fix, verify, re-crawl

```mermaid
sequenceDiagram
    actor U as You
    participant OP as On-Page tab
    participant FC as Fix Center
    participant W as Your website
    participant CR as Crawler
    U->>OP: Issue → Create Fix Task
    OP->>FC: Task created (rule + pages)
    U->>W: Change the page (e.g. add alt text)
    U->>FC: Verify fix
    FC->>W: Re-check affected pages
    alt Fixed
        FC-->>OP: Status = Fixed ("Verified fixed")
    else Not fixed
        FC-->>U: Failed + before/after evidence
    end
    U->>CR: Start crawl (or wait for schedule)
    CR-->>OP: New audit → Resolved / Regressed counts
```

**Example:** the `cake.jpg` missing-alt task → add `alt="Chocolate birthday cake"` → **Verify fix** → *Passed*. The issue now shows **Verified fixed** in Links & Images. `[FIX-01…04]`

Related sidebar pages: **Problems** (all open problems; the badge counts New + Regressed), **Fix Center** (tasks), **SEO issues**, **Accessibility**, **History**.

---

## Stage 8 — Monitor over time

**Tab:** **Audit Monitoring**, with links to *Audit History*, *Compare Audits*, *Issue Lifecycle*, *Audit Schedules*, *Notifications* and *Retention*.

```mermaid
flowchart LR
    A1[Audit #1<br/>12 issues] --> CMP{Compare}
    A2[Audit #2<br/>10 issues] --> CMP
    CMP --> N[New: 1<br/>issue not in #1]
    CMP --> R[Resolved: 3<br/>gone in #2]
    CMP --> P[Persistent: 9<br/>in both]
    CMP --> G[Regressed: 0<br/>fixed before, back again]
```

| Screen | What to do | Example |
|---|---|---|
| **Audit History** | Browse **Audit Snapshots** and **Comparison History**; filter by Date / Status / Type | Open the 21 Nov audit: Overall Score 72; Technical 80, Content 65 |
| **Compare Audits** | Pick two audits | 14 Nov vs 21 Nov: Resolved 3, New 1 |
| **Issue Lifecycle** | Filter New / Persistent / Resolved / Regressed; **View History**; **Update review status** | "Missing title on /about": New → Resolved |
| **Audit Schedules** | **Create Schedule** | Name `Weekly Monday crawl`, Weekly, Monday, 09:00, Asia/Kolkata, All pages |
| **Notification Preferences** | Choose in-app/email events | Audit completed ✔, Regressed issues detected ✔, Weekly performance summary ✔ |
| **Audit Retention & Cleanup** | How long to keep data | Audits 90 days, page detail 30, comparisons 180, Automatic cleanup on |

`[ON-AM-01…10]`

---

## Stage 9 — Reports and sharing

```mermaid
flowchart LR
    A[Create Report<br/>name · type · audit run · sections · filters] --> B[Generating…<br/>progress + estimated time]
    B --> C[Report view<br/>score · section scores · findings · key recommendations]
    C --> D[Export<br/>choose format]
    D --> E[Export Queue & History → Download]
    C --> F[Share by email<br/>teammate emails + message]
```

**Example:** Report name `Acme – Nov audit`, type Full, latest audit run, all sections, format PDF. **Share** to `admin.r1@yourcompany.com` with the message "Please fix the High items by Friday." `[ON-RP-01…06]`

The Weekly Reports page in the sidebar (`/reports`) is separate: it contains automatic weekly summaries.

---

## Stage 10 — Publish changes to your CMS

*(Optional. It appears as "not available" if CMS publishing is switched off for your account.)*

```mermaid
flowchart LR
    C1[Connect CMS<br/>provider · name · site id · auth] --> C2[Test → Save Connection]
    C2 --> R[Approved recommendations]
    R --> P[Preview Changes<br/>current vs proposed]
    P --> AP[Approval → Confirm Publish to CMS]
    AP --> PR[Publishing Progress]
    PR --> RES{Results}
    RES --> OK[Successfully applied]
    RES --> PA[Partially applied]
    RES --> FL[Failed → details / Retry]
    OK --> RB[Request Rollback<br/>if needed]
    PR --> LOG[(CMS Change Audit Log)]
```

**Example:** the approved title for `/about` → Preview shows *Current: (empty)* → *Proposed: About Acme Bakery — Fresh Cakes Since 1998* → Confirm → *Successfully applied*. To undo, use **Request Rollback**; the previous value comes back. `[ON-CMS-01…06]`

---

## Stage 11 — Settings

**Tab:** **Settings**. Sections: *Crawl Scope · Crawl Schedule · Notifications · Advanced Settings*.

| Section | Fields | Example |
|---|---|---|
| Crawl Scope | Crawl source: Website URL / XML Sitemap / Existing discovered URLs | XML Sitemap |
| Crawl Schedule | Frequency, Day of week, Time (AM/PM), Timezone (website timezone) | Weekly, Monday, 9:00 AM |
| Notifications | Crawl completed / failed / partially completed / plan page limit reached; **Email crawl report** after manual and/or scheduled crawls; report recipients | Add `admin.r1@yourcompany.com` |
| Advanced Settings | Retry failed pages, Retry attempts, Delay (seconds), Skip unchanged pages, Stop at plan page limit, Avoid overlapping scheduled jobs; **Choose modules to run automatically** after each crawl | Retry 2 times, 5 s delay, skip unchanged on |

`[ON-ST-01…05]`

---

## Team, plans and limits

```mermaid
flowchart TB
    O[Owner] -->|adds| AD[Admin]
    O -->|adds| ME[Member]
    AD -->|adds| ME
    O --- B[Billing & plan]
    B --> L[Plan allowances<br/>websites · pages per crawl · AI credits]
    L -->|limit reached| U[Upgrade message<br/>feature · limit · used → View plans]
```

- **Members** (`Account → Members`): add people by email and choose a role. Only Owners and Admins can manage members.
- **Billing**: shows the current plan, **Plan allowances** and **Usage this period**. You can change, cancel or resume the plan here.
- **Change password** and **Notifications** are also under Account.

---

## Common messages and what to do

| You see | Meaning | What to do |
|---|---|---|
| **Start Crawl** disabled + "Verify this website" | Ownership not proved | Stage 2 |
| "Crawl in progress" | A crawl is already running | Wait or **Cancel audit** |
| **Skipped (plan limit)** count | More pages than your plan allows | Lower Max Pages, or upgrade |
| "Upgrade required … limit / used" | Plan limit (HTTP 402) | **View plans** |
| "Verification required" | Fix must be verified first (HTTP 409) | Use **Verify fix** in Fix Center |
| "Too many requests" | You clicked too fast (HTTP 429) | Wait a minute and retry |
| "Your session expired" | You were signed out | Sign in again |
| Friendly error + **Retry** | Server unreachable | Retry; if it continues, contact support |
| "CSV export is not available yet" | Feature not built yet | Use **Reports → Export** instead |

---

## Coming next: Off-Page SEO (Release 2)

Off-Page SEO looks at **other websites that link to you**. It ships after Release 1 is stable.

```mermaid
flowchart LR
    D[Discovery<br/>find linking domains] --> BL[Backlinks<br/>extract · check · history]
    BL --> MO[Monitoring<br/>alerts on lost/changed links]
    BL --> Q[Quality<br/>score links by rules]
    CI[Competitor Intelligence<br/>link gaps] --> OP[Opportunities]
    Q --> ST[Strategy<br/>action plan]
    OP --> OU[Outreach<br/>prospects · templates · follow-ups]
    ST --> CA[Campaigns<br/>approvals · content · performance]
    OU --> CA
    CO[Content<br/>library · review · publish] --> CA
    CA --> ROI[ROI<br/>referral traffic · leads · costs]
    AI[AI Growth Manager<br/>agents · tasks · workflows] -.automates.-> ST & OU & CA
```

A separate user manual will be written for Release 2.

---

## Glossary

| Term | Meaning |
|---|---|
| **Audit / Crawl** | One run of the crawler over your website. Each run is saved as a snapshot. |
| **Seed URL** | The page where the crawler starts. |
| **Indexable** | A search engine is allowed to show the page (no `noindex`, not blocked, correct canonical). |
| **Canonical** | The "main" URL of a page, declared with `<link rel="canonical">`. |
| **Thin content** | A page with too little useful text. |
| **Cannibalization** | Two of your pages target the same keyword and compete with each other. |
| **Structured data** | schema.org markup (JSON-LD, Microdata, RDFa) that describes a page to search engines. |
| **Orphan page** | A page that no other page on your site links to. |
| **New / Resolved / Persistent / Regressed** | Comparing two audits: appeared / disappeared / still there / came back after being fixed. |
| **Fix Task** | A work item in Fix Center, closed by a passed verification. |
| **LCP / INP / CLS** | Core Web Vitals: loading speed, responsiveness, visual stability. |
