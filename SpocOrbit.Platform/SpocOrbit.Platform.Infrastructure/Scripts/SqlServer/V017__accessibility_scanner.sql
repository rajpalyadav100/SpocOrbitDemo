-- BE-A11Y-001 / DG-A11Y-001: Accessibility Scanner hardening.
-- Additive and idempotent: rule-mapping reference table (+ seed), review-type/tags/element-count/evidence
-- columns on a11y_findings, per-page scan status on crawl_pages, and the accessibility_scan plan feature.
-- Columns referenced by constraints/indexes created in this same batch go through sp_executesql so the
-- batch compiles before the columns exist.

-- 1. Rule mapping (global reference data, not tenant data)
IF OBJECT_ID(N'dbo.accessibility_rules', N'U') IS NULL
CREATE TABLE dbo.accessibility_rules (
    id                    UNIQUEIDENTIFIER  NOT NULL CONSTRAINT df_accessibility_rules_id DEFAULT NEWID() PRIMARY KEY,
    axe_rule_id           NVARCHAR(80)      NOT NULL,
    platform_rule_code    NVARCHAR(80)      NOT NULL,
    title                 NVARCHAR(150)     NOT NULL,
    description           NVARCHAR(1000)    NOT NULL,
    default_severity      NVARCHAR(20)      NULL,            -- A11ySeverity name (Info|Warning|Error); overrides impact-based severity
    wcag_criteria         NVARCHAR(500)     NOT NULL DEFAULT N'[]',   -- JSON array of success criteria, e.g. ["1.1.1"]
    wcag_level            NVARCHAR(3)       NULL,
    principle             NVARCHAR(20)      NULL,
    is_best_practice      BIT               NOT NULL DEFAULT 0,
    always_manual_review  BIT               NOT NULL DEFAULT 0,
    is_enabled            BIT               NOT NULL DEFAULT 1,
    help_url              NVARCHAR(300)     NULL,
    fix_guidance_key      NVARCHAR(80)      NULL,
    axe_version_added     NVARCHAR(20)      NOT NULL,
    created_at            DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at            DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT ux_accessibility_rules_axe_rule UNIQUE (axe_rule_id),
    CONSTRAINT ck_accessibility_rules_code CHECK (platform_rule_code LIKE N'A11Y[_]%'),
    CONSTRAINT ck_accessibility_rules_sev CHECK (default_severity IS NULL OR default_severity IN (N'Info', N'Warning', N'Error')),
    CONSTRAINT ck_accessibility_rules_level CHECK (wcag_level IS NULL OR wcag_level IN (N'A', N'AA', N'AAA')),
    CONSTRAINT ck_accessibility_rules_principle CHECK (principle IS NULL OR principle IN (N'Perceivable', N'Operable', N'Understandable', N'Robust')),
    CONSTRAINT ck_accessibility_rules_help_url CHECK (help_url IS NULL OR help_url LIKE N'https://dequeuniversity.com/%' OR help_url LIKE N'https://www.w3.org/%'),
    CONSTRAINT ck_accessibility_rules_bp CHECK ((is_best_practice = 1 AND wcag_level IS NULL) OR (is_best_practice = 0 AND wcag_level IS NOT NULL))
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_accessibility_rules_platform_code' AND object_id = OBJECT_ID(N'dbo.accessibility_rules'))
CREATE INDEX ix_accessibility_rules_platform_code ON dbo.accessibility_rules (platform_rule_code);

-- 2. a11y_findings: review type, tags, affected-element count, structured evidence
IF COL_LENGTH(N'dbo.a11y_findings', N'review_type') IS NULL
ALTER TABLE dbo.a11y_findings ADD review_type NVARCHAR(20) NOT NULL
    CONSTRAINT df_a11y_findings_review_type DEFAULT N'Automated'
    CONSTRAINT ck_a11y_findings_review_type CHECK (review_type IN (N'Automated', N'NeedsReview'));
IF COL_LENGTH(N'dbo.a11y_findings', N'tags') IS NULL
ALTER TABLE dbo.a11y_findings ADD tags NVARCHAR(MAX) NOT NULL CONSTRAINT df_a11y_findings_tags DEFAULT N'[]';
IF COL_LENGTH(N'dbo.a11y_findings', N'element_count') IS NULL
ALTER TABLE dbo.a11y_findings ADD element_count INT NULL
    CONSTRAINT ck_a11y_findings_element_count CHECK (element_count IS NULL OR element_count BETWEEN 0 AND 10000);
IF COL_LENGTH(N'dbo.a11y_findings', N'evidence_json') IS NULL
ALTER TABLE dbo.a11y_findings ADD evidence_json NVARCHAR(MAX) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_list' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
EXEC(N'CREATE INDEX ix_a11y_findings_list ON dbo.a11y_findings (organization_id, website_id, crawl_job_id, severity, review_type)');

-- 3. crawl_pages: per-page accessibility scan status
IF COL_LENGTH(N'dbo.crawl_pages', N'a11y_status') IS NULL
ALTER TABLE dbo.crawl_pages ADD a11y_status NVARCHAR(30) NOT NULL
    CONSTRAINT df_crawl_pages_a11y_status DEFAULT N'NotScanned'
    CONSTRAINT ck_crawl_pages_a11y_status CHECK (a11y_status IN
        (N'NotScanned', N'Scanned', N'Failed', N'SkippedNotEntitled', N'SkippedUnverified', N'SkippedNotHtml', N'SkippedPageError', N'SkippedDisabled'));
IF COL_LENGTH(N'dbo.crawl_pages', N'a11y_duration_ms') IS NULL
ALTER TABLE dbo.crawl_pages ADD a11y_duration_ms INT NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'a11y_violation_count') IS NULL
ALTER TABLE dbo.crawl_pages ADD a11y_violation_count INT NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'a11y_incomplete_count') IS NULL
ALTER TABLE dbo.crawl_pages ADD a11y_incomplete_count INT NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'a11y_error_code') IS NULL
ALTER TABLE dbo.crawl_pages ADD a11y_error_code NVARCHAR(40) NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'a11y_axe_version') IS NULL
ALTER TABLE dbo.crawl_pages ADD a11y_axe_version NVARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'a11y_scanned_at') IS NULL
ALTER TABLE dbo.crawl_pages ADD a11y_scanned_at DATETIMEOFFSET(7) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_crawl_pages_a11y_error')
EXEC(N'ALTER TABLE dbo.crawl_pages ADD CONSTRAINT ck_crawl_pages_a11y_error CHECK
    ((a11y_status = N''Failed'' AND a11y_error_code IS NOT NULL) OR (a11y_status <> N''Failed'' AND a11y_error_code IS NULL))');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_pages_a11y_status' AND object_id = OBJECT_ID(N'dbo.crawl_pages'))
EXEC(N'CREATE INDEX ix_crawl_pages_a11y_status ON dbo.crawl_pages (crawl_job_id, a11y_status)');

-- 4. Seed the rule mapping (idempotent upsert by axe_rule_id). Curated set verified against axe 4.13.0;
--    rules not listed here are stored as A11Y_UNMAPPED / NeedsReview until a reviewed row is added.
MERGE dbo.accessibility_rules WITH (HOLDLOCK) AS t
USING (
    SELECT v.axe_rule_id, v.platform_rule_code, v.title, v.description, v.wcag_criteria, v.wcag_level, v.principle,
           v.is_best_practice,
           N'https://dequeuniversity.com/rules/axe/4.13/' + v.axe_rule_id AS help_url
    FROM (VALUES
        (N'image-alt',                     N'A11Y_IMAGE_ALT',                 N'Images have alternative text',                  N'Every image that carries meaning needs a text alternative so screen-reader users get the same information. Decorative images should use alt="".', N'["1.1.1"]', N'A',  N'Perceivable',    0),
        (N'area-alt',                      N'A11Y_AREA_ALT',                  N'Image map areas have alternative text',         N'Each clickable area of an image map needs a text alternative that describes where it leads.', N'["1.1.1"]', N'A',  N'Perceivable',    0),
        (N'object-alt',                    N'A11Y_OBJECT_ALT',                N'Embedded objects have alternative text',        N'Embedded objects need a text alternative so their purpose is available to assistive technology.', N'["1.1.1"]', N'A',  N'Perceivable',    0),
        (N'input-image-alt',               N'A11Y_INPUT_IMAGE_ALT',           N'Image buttons have alternative text',           N'Image buttons need alternative text that describes the action they perform.', N'["1.1.1"]', N'A',  N'Perceivable',    0),
        (N'color-contrast',                N'A11Y_COLOR_CONTRAST',            N'Text has enough colour contrast',               N'Text must have a contrast ratio of at least 4.5:1 (3:1 for large text) against its background.', N'["1.4.3"]', N'AA', N'Perceivable',    0),
        (N'label',                         N'A11Y_FORM_LABEL',                N'Form fields have labels',                       N'Every form field needs a label so assistive technology can announce what to enter.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'select-name',                   N'A11Y_SELECT_NAME',               N'Select menus have an accessible name',          N'Select menus need a name that assistive technology can announce.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'form-field-multiple-labels',    N'A11Y_FORM_FIELD_MULTIPLE_LABELS',N'Form fields do not have multiple labels',       N'A form field with several labels may be announced inconsistently by assistive technology.', N'["3.3.2"]', N'A',  N'Understandable', 0),
        (N'link-name',                     N'A11Y_LINK_NAME',                 N'Links have discernible text',                   N'Links need text (or an accessible name) that describes where they go.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'button-name',                   N'A11Y_BUTTON_NAME',               N'Buttons have discernible text',                 N'Buttons need text (or an accessible name) that describes what they do.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'document-title',                N'A11Y_DOCUMENT_TITLE',            N'Pages have a title',                            N'Each page needs a non-empty title element so people can tell pages and tabs apart.', N'["2.4.2"]', N'A',  N'Operable',       0),
        (N'html-has-lang',                 N'A11Y_HTML_LANG_MISSING',         N'The page declares its language',                N'The html element needs a lang attribute so screen readers use the right pronunciation.', N'["3.1.1"]', N'A',  N'Understandable', 0),
        (N'html-lang-valid',               N'A11Y_HTML_LANG_INVALID',         N'The page language is valid',                    N'The lang attribute on the html element must be a valid language code.', N'["3.1.1"]', N'A',  N'Understandable', 0),
        (N'frame-title',                   N'A11Y_FRAME_TITLE',               N'Frames have a title',                           N'Frames and iframes need a title that describes their content.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-allowed-attr',             N'A11Y_ARIA_ALLOWED_ATTR',         N'ARIA attributes are allowed for the role',      N'Elements may only use ARIA attributes that are supported by their role.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-required-attr',            N'A11Y_ARIA_REQUIRED_ATTR',        N'Required ARIA attributes are present',          N'Elements with an ARIA role must provide every attribute that role requires.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-roles',                    N'A11Y_ARIA_ROLE_INVALID',         N'ARIA roles are valid',                          N'The role attribute must contain a valid ARIA role.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-valid-attr',               N'A11Y_ARIA_ATTR_INVALID',         N'ARIA attributes are valid',                     N'ARIA attribute names must be valid.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-valid-attr-value',         N'A11Y_ARIA_ATTR_VALUE_INVALID',   N'ARIA attribute values are valid',               N'ARIA attributes must have valid values.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-hidden-focus',             N'A11Y_ARIA_HIDDEN_FOCUSABLE',     N'Hidden content is not focusable',               N'Content hidden from assistive technology with aria-hidden must not contain focusable elements.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-input-field-name',         N'A11Y_ARIA_FIELD_NAME',           N'ARIA fields have an accessible name',           N'Custom inputs built with ARIA need a name that assistive technology can announce.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'aria-toggle-field-name',        N'A11Y_ARIA_FIELD_NAME',           N'ARIA fields have an accessible name',           N'Custom toggles built with ARIA need a name that assistive technology can announce.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'nested-interactive',            N'A11Y_NESTED_INTERACTIVE',        N'Interactive controls are not nested',           N'Interactive controls must not be nested inside each other, because assistive technology may not announce them.', N'["4.1.2"]', N'A',  N'Robust',         0),
        (N'duplicate-id',                  N'A11Y_DUPLICATE_ID',              N'IDs are unique',                                N'Every id attribute value must be unique on the page.', N'["4.1.1"]', N'A',  N'Robust',         0),
        (N'duplicate-id-active',           N'A11Y_DUPLICATE_ID',              N'IDs are unique',                                N'Every id attribute value on active elements must be unique on the page.', N'["4.1.1"]', N'A',  N'Robust',         0),
        (N'duplicate-id-aria',             N'A11Y_DUPLICATE_ID',              N'IDs are unique',                                N'IDs used in ARIA attributes and labels must be unique on the page.', N'["4.1.1"]', N'A',  N'Robust',         0),
        (N'list',                          N'A11Y_LIST_STRUCTURE',            N'Lists are structured correctly',                N'Lists must only directly contain list items so their structure is announced correctly.', N'["1.3.1"]', N'A',  N'Perceivable',    0),
        (N'listitem',                      N'A11Y_LIST_STRUCTURE',            N'Lists are structured correctly',                N'List items must be contained in a list.', N'["1.3.1"]', N'A',  N'Perceivable',    0),
        (N'meta-viewport',                 N'A11Y_VIEWPORT_ZOOM_DISABLED',    N'Zooming is not disabled',                       N'The viewport meta tag must not stop people from zooming and scaling the page.', N'["1.4.4"]', N'AA', N'Perceivable',    0),
        (N'video-caption',                 N'A11Y_VIDEO_CAPTION_MISSING',     N'Videos have captions',                          N'Videos with audio need captions for people who cannot hear them.', N'["1.2.2"]', N'A',  N'Perceivable',    0),
        (N'bypass',                        N'A11Y_BYPASS',                    N'Pages let people skip repeated blocks',         N'Provide a way to skip repeated content such as navigation, for example a skip link or landmarks.', N'["2.4.1"]', N'A',  N'Operable',       0),
        (N'link-in-text-block',            N'A11Y_LINK_IN_TEXT_BLOCK',        N'Links are distinguishable from surrounding text',N'Links inside text must be distinguishable by more than colour alone.', N'["1.4.1"]', N'A',  N'Perceivable',    0),
        (N'scrollable-region-focusable',   N'A11Y_SCROLLABLE_REGION_FOCUSABLE',N'Scrollable areas can be reached by keyboard',  N'Scrollable regions must be reachable and usable with a keyboard.', N'["2.1.1"]', N'A',  N'Operable',       0),
        (N'autocomplete-valid',            N'A11Y_AUTOCOMPLETE_VALID',        N'Autocomplete values are valid',                 N'The autocomplete attribute must use a valid value so browsers can fill in personal details.', N'["1.3.5"]', N'AA', N'Perceivable',    0),
        (N'valid-lang',                    N'A11Y_VALID_LANG',                N'Language changes use valid codes',              N'The lang attribute on parts of the page must use a valid language code.', N'["3.1.2"]', N'AA', N'Understandable', 0),
        (N'heading-order',                 N'A11Y_HEADING_ORDER',             N'Headings are in a logical order',               N'Heading levels should only increase by one so the page outline is easy to follow.', N'[]', NULL, NULL, 1),
        (N'landmark-one-main',             N'A11Y_LANDMARK_MAIN_MISSING',     N'The page has one main landmark',                N'A page should have exactly one main landmark so people can jump to the main content.', N'[]', NULL, NULL, 1),
        (N'tabindex',                      N'A11Y_TABINDEX_POSITIVE',         N'Tab order is not forced with positive tabindex',N'Avoid tabindex values greater than 0, which override the natural keyboard order.', N'[]', NULL, NULL, 1),
        (N'region',                        N'A11Y_REGION',                    N'Content is inside landmarks',                   N'All page content should be inside landmark regions so it can be navigated by region.', N'[]', NULL, NULL, 1),
        (N'page-has-heading-one',          N'A11Y_PAGE_HEADING_ONE',          N'The page has a level-one heading',              N'A page should contain a level-one heading that describes it.', N'[]', NULL, NULL, 1),
        (N'empty-heading',                 N'A11Y_EMPTY_HEADING',             N'Headings have content',                         N'Headings should not be empty, because assistive technology announces them as blank.', N'[]', NULL, NULL, 1)
    ) AS v(axe_rule_id, platform_rule_code, title, description, wcag_criteria, wcag_level, principle, is_best_practice)
) AS s
    ON t.axe_rule_id = s.axe_rule_id
WHEN MATCHED THEN
    UPDATE SET platform_rule_code = s.platform_rule_code,
               title = s.title,
               description = s.description,
               wcag_criteria = s.wcag_criteria,
               wcag_level = s.wcag_level,
               principle = s.principle,
               is_best_practice = s.is_best_practice,
               help_url = s.help_url,
               updated_at = SYSDATETIMEOFFSET()
WHEN NOT MATCHED THEN
    INSERT (axe_rule_id, platform_rule_code, title, description, wcag_criteria, wcag_level, principle,
            is_best_practice, help_url, axe_version_added)
    VALUES (s.axe_rule_id, s.platform_rule_code, s.title, s.description, s.wcag_criteria, s.wcag_level, s.principle,
            s.is_best_practice, s.help_url, N'4.13.0');

-- 5. Plan feature: accessibility_scan (Starter, Pro, Agency; Free is not scanned - product to confirm).
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'accessibility_scan' AS feature_code,
           CAST(NULL AS BIGINT) AS numeric_limit,
           CASE WHEN p.code = 0 THEN 0 ELSE 1 END AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN MATCHED THEN
    UPDATE SET is_enabled = s.is_enabled, updated_at = SYSDATETIMEOFFSET()
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
