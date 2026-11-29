/*
 DG-ON-003 - SEO_PageFacts claim lease for the extraction worker.
 Forward-only, additive and idempotent. A single batch (no GO): the migrator runs each script in one transaction.
 claimed_at is stamped when the worker claims a Pending row; a claim older than the lease is treated as abandoned and re-claimed
 (crash recovery). No data is changed and nothing existing is altered.
*/
IF COL_LENGTH(N'dbo.SEO_PageFacts', N'claimed_at') IS NULL
    ALTER TABLE dbo.SEO_PageFacts ADD claimed_at DATETIMEOFFSET(7) NULL;
