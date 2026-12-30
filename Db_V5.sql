/* ============================================================
   VOTING SYSTEM DATABASE - VERSION 5
   Adds participant access email tracking columns to Tbl_User_Event
   without resetting existing data.
   Target database: VotingSystemDb
   ============================================================ */

USE VotingSystemDb;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Tbl_User_Event', N'email_sent') IS NULL
BEGIN
    ALTER TABLE dbo.Tbl_User_Event
    ADD email_sent BIT NOT NULL
        CONSTRAINT DF_Tbl_UserEvent_EmailSent DEFAULT (0);
END;
GO

IF COL_LENGTH(N'dbo.Tbl_User_Event', N'email_sent_at') IS NULL
BEGIN
    ALTER TABLE dbo.Tbl_User_Event
    ADD email_sent_at DATETIME2 NULL;
END;
GO
