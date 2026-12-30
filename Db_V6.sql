/* ============================================================
   VOTING SYSTEM DATABASE - VERSION 6
   Allows optional Gmail App Password (NULL) on Tbl_Email_Account
   without resetting existing data.
   Target database: VotingSystemDb
   ============================================================ */

USE VotingSystemDb;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Tbl_Email_Account')
      AND name = N'encrypted_app_password'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE dbo.Tbl_Email_Account
    ALTER COLUMN encrypted_app_password NVARCHAR(2000) NULL;
END;
GO
