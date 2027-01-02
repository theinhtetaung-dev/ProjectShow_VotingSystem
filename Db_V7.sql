/* ============================================================
   VOTING SYSTEM DATABASE - VERSION 7
   Adds team_name and photo_url columns to Tbl_Project
   without resetting existing data.
   Target database: VotingSystemDb
   ============================================================ */

USE VotingSystemDb;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Tbl_Project', N'team_name') IS NULL
BEGIN
    ALTER TABLE dbo.Tbl_Project
    ADD team_name NVARCHAR(200) NULL;
END;
GO

IF COL_LENGTH(N'dbo.Tbl_Project', N'photo_url') IS NULL
BEGIN
    ALTER TABLE dbo.Tbl_Project
    ADD photo_url NVARCHAR(500) NULL;
END;
GO
