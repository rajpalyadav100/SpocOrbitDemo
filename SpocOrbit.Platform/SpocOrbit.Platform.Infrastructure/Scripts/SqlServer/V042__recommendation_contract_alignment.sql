/*
 BE-ON-011 - Align the recommendation schema with the DG-ON-011 UI contract (SQL Server, dbo schema).
 Forward-only and idempotent (every step is guarded and safe to re-run). One batch (no GO, no transaction control: the migrator wraps each script).
 V041 is never edited; this script only widens or adds what the UI contract needs:
   1. seo_page_recommendations.title            widened to 500 characters (the form allows a 500 character recommendation text)
   2. seo_page_recommendations.ai_suggestion_json  the AI suggestion text kept with the recommendation (title / meta description / content)
   3. seo_recommendation_settings.allowed_models_json  the models an organization allows (a list, not a single value)
   4. recommendation_type / source check constraints widened: the UI treats title and meta description as ONE type (TitleMeta), adds an Other type and a
      Manual source, and names the combined source RuleAndAi. The legacy values stay allowed so existing rows remain valid.
 Widening a check constraint cannot be done in place, so the guarded swap below drops and re-adds ONLY those two constraints; no data is changed.
*/

SET NOCOUNT ON;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.seo_page_recommendations') AND name = N'title' AND max_length < 1000)
    ALTER TABLE dbo.seo_page_recommendations ALTER COLUMN title NVARCHAR(500) NOT NULL;

IF COL_LENGTH(N'dbo.seo_page_recommendations', N'ai_suggestion_json') IS NULL
    ALTER TABLE dbo.seo_page_recommendations ADD ai_suggestion_json NVARCHAR(MAX) NULL;

IF COL_LENGTH(N'dbo.seo_recommendation_settings', N'allowed_models_json') IS NULL
    ALTER TABLE dbo.seo_recommendation_settings ADD allowed_models_json NVARCHAR(MAX) NULL;

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_seo_page_recommendations_type' AND parent_object_id = OBJECT_ID(N'dbo.seo_page_recommendations') AND definition NOT LIKE N'%TitleMeta%')
BEGIN
    ALTER TABLE dbo.seo_page_recommendations DROP CONSTRAINT CK_seo_page_recommendations_type;
    ALTER TABLE dbo.seo_page_recommendations ADD CONSTRAINT CK_seo_page_recommendations_type
        CHECK (recommendation_type IN (N'TitleMeta', N'HeadingOutline', N'ContentBrief', N'FaqIdeas', N'InternalLinks', N'Other', N'TitleOptimization', N'MetaDescription'));
END;

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_seo_page_recommendations_source' AND parent_object_id = OBJECT_ID(N'dbo.seo_page_recommendations') AND definition NOT LIKE N'%RuleAndAi%')
BEGIN
    ALTER TABLE dbo.seo_page_recommendations DROP CONSTRAINT CK_seo_page_recommendations_source;
    ALTER TABLE dbo.seo_page_recommendations ADD CONSTRAINT CK_seo_page_recommendations_source
        CHECK (source IN (N'Rule', N'Ai', N'RuleAndAi', N'Manual', N'RuleAi'));
END;
