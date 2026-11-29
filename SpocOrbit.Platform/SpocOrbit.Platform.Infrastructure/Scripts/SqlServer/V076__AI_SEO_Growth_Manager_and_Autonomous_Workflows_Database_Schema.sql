/*
DG-OFF-013 — AI SEO Growth Manager and Autonomous Workflows
Database: Microsoft SQL Server
Schema: dbo
Architecture: Existing SpocOrbit MVC monolithic application

Conditional tables:
  1. dbo.off_page_agent_tasks
  2. dbo.off_page_agent_executions
  3. dbo.off_page_workflows
  4. dbo.off_page_workflow_executions

IMPORTANT:
- Reuse existing organization, user, website, AI gateway/model/prompt,
  credentials, queue/worker/scheduler, audit, notification, campaign,
  opportunity, prospect, content and backlink infrastructure.
- These tables store Off-Page agent task/workflow orchestration metadata
  and execution history. They are not a replacement for the shared AI
  gateway, agent runtime, task queue, scheduler or audit framework.
- Confirm deployed key types and table names before adding optional FKs.
- This script is a schema draft and has not been executed.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

/* ============================================================
   1. AGENT TASKS
   One requested unit of work assigned to an agent/capability.
   ============================================================ */
IF OBJECT_ID(N'dbo.off_page_agent_tasks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_agent_tasks
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_agent_tasks PRIMARY KEY
            CONSTRAINT DF_off_page_agent_tasks_id DEFAULT NEWSEQUENTIALID(),

        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,

        -- Optional business context; references are validated by services.
        campaign_id              UNIQUEIDENTIFIER NULL,
        campaign_item_id         UNIQUEIDENTIFIER NULL,
        opportunity_id           UNIQUEIDENTIFIER NULL,
        prospect_id              UNIQUEIDENTIFIER NULL,
        content_asset_id         UNIQUEIDENTIFIER NULL,
        backlink_id              UNIQUEIDENTIFIER NULL,

        -- Agent identity is a logical key in the existing agent registry/config.
        agent_key                NVARCHAR(100) NOT NULL,
        task_type                NVARCHAR(100) NOT NULL,
        task_name                NVARCHAR(250) NOT NULL,
        task_description         NVARCHAR(2000) NULL,

        priority                 TINYINT NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_priority DEFAULT (3),
        status                   NVARCHAR(24) NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_status DEFAULT N'Pending',

        -- Inputs/outputs are references or scoped JSON; secrets must never be stored.
        input_json               NVARCHAR(MAX) NULL,
        context_references_json  NVARCHAR(MAX) NULL,
        output_summary           NVARCHAR(4000) NULL,
        output_references_json   NVARCHAR(MAX) NULL,

        -- Approval and autonomy guardrails.
        requires_approval        BIT NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_requires_approval DEFAULT (0),
        approval_status          NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_approval_status DEFAULT N'NotRequired',
        approved_by_user_id      UNIQUEIDENTIFIER NULL,
        approved_at              DATETIMEOFFSET(0) NULL,

        -- Shared queue/scheduler correlation; not a second queue.
        queue_reference          NVARCHAR(200) NULL,
        idempotency_key          NVARCHAR(250) NULL,
        scheduled_at             DATETIMEOFFSET(0) NULL,
        started_at               DATETIMEOFFSET(0) NULL,
        completed_at             DATETIMEOFFSET(0) NULL,
        cancelled_at             DATETIMEOFFSET(0) NULL,

        attempt_count            INT NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_attempt_count DEFAULT (0),
        max_attempts             INT NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_max_attempts DEFAULT (3),
        last_error_code          NVARCHAR(100) NULL,
        last_error_message       NVARCHAR(2000) NULL,

        requested_by_user_id     UNIQUEIDENTIFIER NULL,
        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_agent_tasks_updated DEFAULT SYSDATETIMEOFFSET(),

        row_version              ROWVERSION NOT NULL,

        CONSTRAINT FK_off_page_agent_tasks_website
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT CK_off_page_agent_tasks_priority
            CHECK (priority BETWEEN 1 AND 5),

        CONSTRAINT CK_off_page_agent_tasks_status
            CHECK (status IN
            (
                N'Pending',
                N'Queued',
                N'AwaitingApproval',
                N'Running',
                N'Completed',
                N'PartiallyCompleted',
                N'Failed',
                N'RetryScheduled',
                N'Cancelled',
                N'Skipped'
            )),

        CONSTRAINT CK_off_page_agent_tasks_approval_status
            CHECK (approval_status IN
            (
                N'NotRequired',
                N'Pending',
                N'Approved',
                N'Rejected',
                N'Expired'
            )),

        CONSTRAINT CK_off_page_agent_tasks_attempts
            CHECK (attempt_count >= 0 AND max_attempts >= 1),

        CONSTRAINT CK_off_page_agent_tasks_input_json
            CHECK (input_json IS NULL OR ISJSON(input_json) = 1),

        CONSTRAINT CK_off_page_agent_tasks_context_json
            CHECK (context_references_json IS NULL OR ISJSON(context_references_json) = 1),

        CONSTRAINT CK_off_page_agent_tasks_output_json
            CHECK (output_references_json IS NULL OR ISJSON(output_references_json) = 1),

        CONSTRAINT CK_off_page_agent_tasks_approval
            CHECK
            (
                (approved_at IS NULL AND approved_by_user_id IS NULL)
                OR
                (approved_at IS NOT NULL AND approved_by_user_id IS NOT NULL)
            )
    );
END;

/* ============================================================
   2. AGENT EXECUTIONS
   One row per actual attempt/run of an agent task.
   ============================================================ */
IF OBJECT_ID(N'dbo.off_page_agent_executions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_agent_executions
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_agent_executions PRIMARY KEY
            CONSTRAINT DF_off_page_agent_executions_id DEFAULT NEWSEQUENTIALID(),

        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,
        agent_task_id            UNIQUEIDENTIFIER NOT NULL,

        execution_number         INT NOT NULL,
        status                   NVARCHAR(24) NOT NULL
            CONSTRAINT DF_off_page_agent_executions_status DEFAULT N'Queued',

        -- References to shared AI gateway/model/prompt execution metadata.
        ai_gateway_reference     NVARCHAR(200) NULL,
        model_key                NVARCHAR(150) NULL,
        prompt_version_reference NVARCHAR(150) NULL,
        provider_request_id      NVARCHAR(250) NULL,

        worker_job_reference     NVARCHAR(200) NULL,
        correlation_id           NVARCHAR(200) NULL,

        started_at               DATETIMEOFFSET(0) NULL,
        completed_at             DATETIMEOFFSET(0) NULL,
        duration_ms              BIGINT NULL,

        input_tokens             BIGINT NULL,
        output_tokens            BIGINT NULL,
        total_tokens             BIGINT NULL,
        estimated_cost           DECIMAL(19,8) NULL,
        cost_currency_code       CHAR(3) NULL,

        result_summary           NVARCHAR(4000) NULL,
        result_json              NVARCHAR(MAX) NULL,
        error_code               NVARCHAR(100) NULL,
        error_message            NVARCHAR(2000) NULL,

        retryable                BIT NOT NULL
            CONSTRAINT DF_off_page_agent_executions_retryable DEFAULT (0),

        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_agent_executions_created DEFAULT SYSDATETIMEOFFSET(),

        CONSTRAINT FK_off_page_agent_executions_task
            FOREIGN KEY (agent_task_id)
            REFERENCES dbo.off_page_agent_tasks(id),

        CONSTRAINT FK_off_page_agent_executions_website
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT UQ_off_page_agent_executions_task_attempt
            UNIQUE (agent_task_id, execution_number),

        CONSTRAINT CK_off_page_agent_executions_number
            CHECK (execution_number >= 1),

        CONSTRAINT CK_off_page_agent_executions_status
            CHECK (status IN
            (
                N'Queued',
                N'Running',
                N'Completed',
                N'PartiallyCompleted',
                N'Failed',
                N'TimedOut',
                N'Cancelled'
            )),

        CONSTRAINT CK_off_page_agent_executions_duration
            CHECK (duration_ms IS NULL OR duration_ms >= 0),

        CONSTRAINT CK_off_page_agent_executions_tokens
            CHECK
            (
                (input_tokens IS NULL OR input_tokens >= 0)
                AND (output_tokens IS NULL OR output_tokens >= 0)
                AND (total_tokens IS NULL OR total_tokens >= 0)
            ),

        CONSTRAINT CK_off_page_agent_executions_cost
            CHECK (estimated_cost IS NULL OR estimated_cost >= 0),

        CONSTRAINT CK_off_page_agent_executions_currency
            CHECK
            (
                cost_currency_code IS NULL
                OR cost_currency_code LIKE '[A-Z][A-Z][A-Z]'
            ),

        CONSTRAINT CK_off_page_agent_executions_result_json
            CHECK (result_json IS NULL OR ISJSON(result_json) = 1)
    );
END;

/* ============================================================
   3. WORKFLOWS
   Reusable definitions/templates for coordinated agent steps.
   ============================================================ */
IF OBJECT_ID(N'dbo.off_page_workflows', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_workflows
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_workflows PRIMARY KEY
            CONSTRAINT DF_off_page_workflows_id DEFAULT NEWSEQUENTIALID(),

        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NULL,

        workflow_key             NVARCHAR(120) NOT NULL,
        workflow_name            NVARCHAR(250) NOT NULL,
        description              NVARCHAR(2000) NULL,
        workflow_category        NVARCHAR(80) NOT NULL,

        version_number           INT NOT NULL
            CONSTRAINT DF_off_page_workflows_version DEFAULT (1),
        status                   NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_workflows_status DEFAULT N'Draft',

        -- Versioned workflow definition: steps, dependencies, branches and guards.
        definition_json          NVARCHAR(MAX) NOT NULL,
        input_schema_json        NVARCHAR(MAX) NULL,
        output_schema_json       NVARCHAR(MAX) NULL,

        trigger_type             NVARCHAR(30) NOT NULL
            CONSTRAINT DF_off_page_workflows_trigger DEFAULT N'Manual',
        trigger_configuration_json NVARCHAR(MAX) NULL,

        requires_approval        BIT NOT NULL
            CONSTRAINT DF_off_page_workflows_requires_approval DEFAULT (1),
        autonomy_mode            NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_workflows_autonomy DEFAULT N'Assisted',

        max_parallel_tasks       SMALLINT NOT NULL
            CONSTRAINT DF_off_page_workflows_parallel DEFAULT (1),
        max_workflow_duration_minutes INT NULL,

        created_by_user_id       UNIQUEIDENTIFIER NULL,
        updated_by_user_id       UNIQUEIDENTIFIER NULL,
        published_at             DATETIMEOFFSET(0) NULL,
        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_workflows_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_workflows_updated DEFAULT SYSDATETIMEOFFSET(),

        row_version              ROWVERSION NOT NULL,

        CONSTRAINT CK_off_page_workflows_version
            CHECK (version_number >= 1),

        CONSTRAINT CK_off_page_workflows_status
            CHECK (status IN (N'Draft', N'Published', N'Paused', N'Archived')),

        CONSTRAINT CK_off_page_workflows_trigger
            CHECK (trigger_type IN
            (
                N'Manual',
                N'Scheduled',
                N'Event',
                N'Condition',
                N'Campaign',
                N'Other'
            )),

        CONSTRAINT CK_off_page_workflows_autonomy
            CHECK (autonomy_mode IN
            (
                N'Assisted',
                N'ApprovalRequired',
                N'AutonomousWithinLimits'
            )),

        CONSTRAINT CK_off_page_workflows_parallel
            CHECK (max_parallel_tasks BETWEEN 1 AND 100),

        CONSTRAINT CK_off_page_workflows_duration
            CHECK
            (
                max_workflow_duration_minutes IS NULL
                OR max_workflow_duration_minutes > 0
            ),

        CONSTRAINT CK_off_page_workflows_definition_json
            CHECK (ISJSON(definition_json) = 1),

        CONSTRAINT CK_off_page_workflows_input_schema_json
            CHECK (input_schema_json IS NULL OR ISJSON(input_schema_json) = 1),

        CONSTRAINT CK_off_page_workflows_output_schema_json
            CHECK (output_schema_json IS NULL OR ISJSON(output_schema_json) = 1),

        CONSTRAINT CK_off_page_workflows_trigger_json
            CHECK
            (
                trigger_configuration_json IS NULL
                OR ISJSON(trigger_configuration_json) = 1
            )
    );
END;

/* ============================================================
   4. WORKFLOW EXECUTIONS
   One row per workflow run, linked to its immutable workflow version.
   ============================================================ */
IF OBJECT_ID(N'dbo.off_page_workflow_executions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_workflow_executions
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_workflow_executions_id PRIMARY KEY
            CONSTRAINT DF_off_page_workflow_executions_id DEFAULT NEWSEQUENTIALID(),

        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,
        workflow_id              UNIQUEIDENTIFIER NOT NULL,

        workflow_version_number  INT NOT NULL,
        status                   NVARCHAR(24) NOT NULL
            CONSTRAINT DF_off_page_workflow_executions_status DEFAULT N'Queued',

        trigger_type             NVARCHAR(30) NOT NULL,
        trigger_reference        NVARCHAR(200) NULL,
        queue_reference          NVARCHAR(200) NULL,
        correlation_id           NVARCHAR(200) NULL,
        idempotency_key           NVARCHAR(250) NULL,

        input_json               NVARCHAR(MAX) NULL,
        output_summary           NVARCHAR(4000) NULL,
        output_json              NVARCHAR(MAX) NULL,

        total_tasks              INT NOT NULL
            CONSTRAINT DF_off_page_workflow_executions_total DEFAULT (0),
        completed_tasks          INT NOT NULL
            CONSTRAINT DF_off_page_workflow_executions_completed DEFAULT (0),
        failed_tasks             INT NOT NULL
            CONSTRAINT DF_off_page_workflow_executions_failed DEFAULT (0),
        skipped_tasks            INT NOT NULL
            CONSTRAINT DF_off_page_workflow_executions_skipped DEFAULT (0),

        approval_status          NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_workflow_executions_approval DEFAULT N'NotRequired',
        approved_by_user_id      UNIQUEIDENTIFIER NULL,
        approved_at              DATETIMEOFFSET(0) NULL,

        started_at               DATETIMEOFFSET(0) NULL,
        completed_at             DATETIMEOFFSET(0) NULL,
        cancelled_at             DATETIMEOFFSET(0) NULL,
        error_code               NVARCHAR(100) NULL,
        error_message            NVARCHAR(2000) NULL,

        created_by_user_id       UNIQUEIDENTIFIER NULL,
        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_workflow_executions_created DEFAULT SYSDATETIMEOFFSET(),

        row_version              ROWVERSION NOT NULL,

        CONSTRAINT FK_off_page_workflow_executions_workflow
            FOREIGN KEY (workflow_id) REFERENCES dbo.off_page_workflows(id),

        CONSTRAINT FK_off_page_workflow_executions_website
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT CK_off_page_workflow_executions_version
            CHECK (workflow_version_number >= 1),

        CONSTRAINT CK_off_page_workflow_executions_status
            CHECK (status IN
            (
                N'Queued',
                N'AwaitingApproval',
                N'Running',
                N'Paused',
                N'Completed',
                N'PartiallyCompleted',
                N'Failed',
                N'Cancelled',
                N'TimedOut'
            )),

        CONSTRAINT CK_off_page_workflow_executions_trigger
            CHECK (trigger_type IN
            (
                N'Manual',
                N'Scheduled',
                N'Event',
                N'Condition',
                N'Campaign',
                N'Other'
            )),

        CONSTRAINT CK_off_page_workflow_executions_approval
            CHECK (approval_status IN
            (
                N'NotRequired',
                N'Pending',
                N'Approved',
                N'Rejected',
                N'Expired'
            )),

        CONSTRAINT CK_off_page_workflow_executions_counts
            CHECK
            (
                total_tasks >= 0
                AND completed_tasks >= 0
                AND failed_tasks >= 0
                AND skipped_tasks >= 0
                AND completed_tasks + failed_tasks + skipped_tasks <= total_tasks
            ),

        CONSTRAINT CK_off_page_workflow_executions_input_json
            CHECK (input_json IS NULL OR ISJSON(input_json) = 1),

        CONSTRAINT CK_off_page_workflow_executions_output_json
            CHECK (output_json IS NULL OR ISJSON(output_json) = 1),

        CONSTRAINT CK_off_page_workflow_executions_approval_pair
            CHECK
            (
                (approved_at IS NULL AND approved_by_user_id IS NULL)
                OR
                (approved_at IS NOT NULL AND approved_by_user_id IS NOT NULL)
            )
    );
END;

/* ============================================================
   INDEXES
   ============================================================ */

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_agent_tasks_website_status_priority'
      AND object_id = OBJECT_ID(N'dbo.off_page_agent_tasks')
)
    CREATE INDEX IX_off_page_agent_tasks_website_status_priority
        ON dbo.off_page_agent_tasks
        (organization_id, website_id, status, priority, created_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_agent_tasks_agent_created'
      AND object_id = OBJECT_ID(N'dbo.off_page_agent_tasks')
)
    CREATE INDEX IX_off_page_agent_tasks_agent_created
        ON dbo.off_page_agent_tasks (agent_key, created_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_off_page_agent_tasks_idempotency'
      AND object_id = OBJECT_ID(N'dbo.off_page_agent_tasks')
)
    CREATE UNIQUE INDEX UX_off_page_agent_tasks_idempotency
        ON dbo.off_page_agent_tasks (organization_id, website_id, idempotency_key)
        WHERE idempotency_key IS NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_agent_executions_task_created'
      AND object_id = OBJECT_ID(N'dbo.off_page_agent_executions')
)
    CREATE INDEX IX_off_page_agent_executions_task_created
        ON dbo.off_page_agent_executions (agent_task_id, created_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_agent_executions_website_status'
      AND object_id = OBJECT_ID(N'dbo.off_page_agent_executions')
)
    CREATE INDEX IX_off_page_agent_executions_website_status
        ON dbo.off_page_agent_executions
        (organization_id, website_id, status, created_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_off_page_workflows_scope_key_version'
      AND object_id = OBJECT_ID(N'dbo.off_page_workflows')
)
    CREATE UNIQUE INDEX UX_off_page_workflows_scope_key_version
        ON dbo.off_page_workflows
        (organization_id, website_id, workflow_key, version_number)
        WHERE website_id IS NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_workflows_org_status'
      AND object_id = OBJECT_ID(N'dbo.off_page_workflows')
)
    CREATE INDEX IX_off_page_workflows_org_status
        ON dbo.off_page_workflows (organization_id, status, workflow_category);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_workflow_executions_workflow_created'
      AND object_id = OBJECT_ID(N'dbo.off_page_workflow_executions')
)
    CREATE INDEX IX_off_page_workflow_executions_workflow_created
        ON dbo.off_page_workflow_executions (workflow_id, created_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_workflow_executions_website_status'
      AND object_id = OBJECT_ID(N'dbo.off_page_workflow_executions')
)
    CREATE INDEX IX_off_page_workflow_executions_website_status
        ON dbo.off_page_workflow_executions
        (organization_id, website_id, status, created_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_off_page_workflow_executions_idempotency'
      AND object_id = OBJECT_ID(N'dbo.off_page_workflow_executions')
)
    CREATE UNIQUE INDEX UX_off_page_workflow_executions_idempotency
        ON dbo.off_page_workflow_executions
        (organization_id, website_id, idempotency_key)
        WHERE idempotency_key IS NOT NULL;

COMMIT TRANSACTION;
GO

/*
IMPLEMENTATION / SCHEMA RECONCILIATION NOTES

1. Verify dbo.websites(id) is the deployed UNIQUEIDENTIFIER primary key.
2. Confirm the actual PK/FK types and names for DG-OFF-010 campaigns/items,
   DG-OFF-007 opportunities, DG-OFF-008 prospects, DG-OFF-009 content assets
   and DG-OFF-003 backlinks before adding optional foreign keys.
3. Agent keys, model keys, prompt versions, queue references and provider
   request IDs are logical/external references. Do not duplicate AI gateway,
   agent registry, model configuration, prompt management or queue tables.
4. Workflow definition JSON must be schema-versioned and validated by the
   application. Published workflow versions should be immutable; edits should
   publish a new version. Workflow executions retain the exact version number.
5. If website_id is NULL for organization-wide reusable workflow definitions,
   add a separate filtered unique index for organization-level workflow keys
   after confirming desired uniqueness rules. The website-scoped index above
   intentionally covers non-NULL website_id only.
6. Ensure all task/execution/workflow references belong to the same organization
   and website. Enforce this in service logic or verified composite FKs.
7. Use existing audit infrastructure for workflow edits, publication, approvals,
   task state transitions and execution actions. Do not add a duplicate audit log.
8. Do not store secrets, access tokens, raw credentials or unrestricted personal
   data in input/output/context JSON.
9. Approval is required before externally visible or commercially sensitive
   actions (outreach sending, paid placement, partnership commitment, content
   publication or budget-affecting action) according to DG-OFF-008/009/010
   permissions and policies. AutonomousWithinLimits must still enforce approved
   action types, budgets, recipients, quotas and tenant permissions.
10. The shared worker/queue remains the execution transport. queue_reference
    and worker_job_reference are correlation values only.
11. Agent execution rows represent individual attempts. Retry creates a new
    execution_number; it must not overwrite prior attempt history.
12. If step-level workflow execution detail is needed, first check whether the
    existing workflow/worker execution infrastructure already stores it. Do not
    add a fifth table unless that discovery proves it necessary and the schema
    change is approved.
13. Apply using the application's standard EF Core migration/deployment process.
    This script has not been executed.
*/
