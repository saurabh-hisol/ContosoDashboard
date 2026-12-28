IF OBJECT_ID(N'[dbo].[Documents]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Documents] (
        [DocumentId] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [Title] nvarchar(255) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [Category] nvarchar(50) NOT NULL,
        [OriginalFileName] nvarchar(255) NOT NULL,
        [StorageKey] nvarchar(255) NULL,
        [ContentType] nvarchar(255) NOT NULL,
        [FileExtension] nvarchar(16) NOT NULL,
        [FileSizeBytes] bigint NOT NULL,
        [AvailabilityStatus] nvarchar(30) NOT NULL,
        [UploaderUserId] int NOT NULL,
        [UploadedAtUtc] datetime2 NOT NULL,
        [ProjectId] int NULL,
        [TaskId] int NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [CK_Document_FileSize] CHECK ([FileSizeBytes] >= 1 AND [FileSizeBytes] <= 25000000),
        CONSTRAINT [CK_Document_Category] CHECK ([Category] IN (N'Project Documents',N'Team Resources',N'Personal Files',N'Reports',N'Presentations',N'Other'))
    );
END;
IF OBJECT_ID(N'[dbo].[DocumentScanJobs]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DocumentScanJobs] (
        [DocumentScanJobId] uniqueidentifier NOT NULL PRIMARY KEY,
        [DocumentId] int NOT NULL,
        [Operation] nvarchar(20) NOT NULL,
        [Generation] int NOT NULL,
        [QuarantineKey] nvarchar(255) NOT NULL,
        [Sha256] nvarchar(64) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [RequestedAtUtc] datetime2 NOT NULL,
        [EnqueuedAtUtc] datetime2 NULL,
        [AttemptCount] int NOT NULL,
        [CompletedAtUtc] datetime2 NULL,
        [FailureCode] nvarchar(64) NULL,
        CONSTRAINT [FK_DocumentScanJobs_Documents] FOREIGN KEY ([DocumentId]) REFERENCES [dbo].[Documents]([DocumentId]) ON DELETE CASCADE
    );
END;
IF OBJECT_ID(N'[dbo].[DocumentTags]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DocumentTags] (
        [DocumentTagId] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [DocumentId] int NOT NULL,
        [Value] nvarchar(50) NOT NULL,
        [NormalizedValue] nvarchar(50) NOT NULL,
        CONSTRAINT [FK_DocumentTags_Documents] FOREIGN KEY ([DocumentId]) REFERENCES [dbo].[Documents]([DocumentId]) ON DELETE CASCADE,
        CONSTRAINT [UQ_DocumentTags_Normalized] UNIQUE ([DocumentId], [NormalizedValue])
    );
END;
IF OBJECT_ID(N'[dbo].[DocumentShares]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DocumentShares] (
        [DocumentShareId] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [DocumentId] int NOT NULL,
        [GrantedByUserId] int NOT NULL,
        [RecipientUserId] int NULL,
        [RecipientDepartment] nvarchar(100) NULL,
        [GrantedAtUtc] datetime2 NOT NULL,
        [RevokedAtUtc] datetime2 NULL,
        CONSTRAINT [FK_DocumentShares_Documents] FOREIGN KEY ([DocumentId]) REFERENCES [dbo].[Documents]([DocumentId]) ON DELETE CASCADE,
        CONSTRAINT [CK_DocumentShares_ExactlyOneRecipient] CHECK (
            ([RecipientUserId] IS NOT NULL AND [RecipientDepartment] IS NULL) OR
            ([RecipientUserId] IS NULL AND [RecipientDepartment] IS NOT NULL)
        )
    );
END;
IF OBJECT_ID(N'[dbo].[DocumentActivities]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DocumentActivities] (
        [DocumentActivityId] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [DocumentId] int NULL,
        [DocumentIdentifier] nvarchar(255) NOT NULL,
        [ActorUserId] int NOT NULL,
        [Action] int NOT NULL,
        [OccurredAtUtc] datetime2 NOT NULL,
        [Details] nvarchar(1000) NULL,
        CONSTRAINT [FK_DocumentActivities_Documents] FOREIGN KEY ([DocumentId]) REFERENCES [dbo].[Documents]([DocumentId]) ON DELETE SET NULL
    );
END;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Documents_UploaderUserId_UploadedAtUtc')
    CREATE INDEX [IX_Documents_UploaderUserId_UploadedAtUtc] ON [dbo].[Documents]([UploaderUserId], [UploadedAtUtc]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Documents_ProjectId_UploadedAtUtc')
    CREATE INDEX [IX_Documents_ProjectId_UploadedAtUtc] ON [dbo].[Documents]([ProjectId], [UploadedAtUtc]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Documents_TaskId')
    CREATE INDEX [IX_Documents_TaskId] ON [dbo].[Documents]([TaskId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Documents_Category_UploadedAtUtc')
    CREATE INDEX [IX_Documents_Category_UploadedAtUtc] ON [dbo].[Documents]([Category], [UploadedAtUtc]);
