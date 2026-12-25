/* LocalImageViewer 数据库初始化脚本（可重复执行）*/

IF DB_ID(N'LocalImageViewer') IS NULL
BEGIN
    CREATE DATABASE [LocalImageViewer];
END
GO

USE [LocalImageViewer];
GO

/* ---------- 1. 图片索引 ---------- */
IF OBJECT_ID(N'dbo.ImageIndex', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ImageIndex
    (
        ImageId      INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_ImageIndex PRIMARY KEY,
        FilePath     NVARCHAR(450)      NOT NULL,
        FileName     NVARCHAR(260)      NOT NULL,
        Extension    NVARCHAR(20)       NOT NULL,
        FileSize     BIGINT             NOT NULL,
        Width        INT                NOT NULL,
        Height       INT                NOT NULL,
        LastModified DATETIME2(0)       NOT NULL,
        IsAvailable  BIT                NOT NULL CONSTRAINT DF_ImageIndex_IsAvailable DEFAULT (1),
        IndexedAt    DATETIME2(0)       NOT NULL CONSTRAINT DF_ImageIndex_IndexedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT UQ_ImageIndex_FilePath UNIQUE (FilePath)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ImageIndex_Extension' AND object_id = OBJECT_ID(N'dbo.ImageIndex'))
    CREATE INDEX IX_ImageIndex_Extension ON dbo.ImageIndex (Extension);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ImageIndex_FileName' AND object_id = OBJECT_ID(N'dbo.ImageIndex'))
    CREATE INDEX IX_ImageIndex_FileName ON dbo.ImageIndex (FileName);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ImageIndex_LastModified' AND object_id = OBJECT_ID(N'dbo.ImageIndex'))
    CREATE INDEX IX_ImageIndex_LastModified ON dbo.ImageIndex (LastModified);
GO

/* ---------- 2. 标签 ---------- */
IF OBJECT_ID(N'dbo.Tags', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tags
    (
        TagId     INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Tags PRIMARY KEY,
        TagName   NVARCHAR(50)       NOT NULL,
        CreatedAt DATETIME2(0)       NOT NULL CONSTRAINT DF_Tags_CreatedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT UQ_Tags_TagName UNIQUE (TagName)
    );
END
GO

/* ---------- 3. 图片-标签关联 ---------- */
IF OBJECT_ID(N'dbo.ImageTags', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ImageTags
    (
        ImageId INT NOT NULL,
        TagId   INT NOT NULL,
        CONSTRAINT PK_ImageTags PRIMARY KEY (ImageId, TagId),
        CONSTRAINT FK_ImageTags_ImageIndex FOREIGN KEY (ImageId) REFERENCES dbo.ImageIndex (ImageId) ON DELETE CASCADE,
        CONSTRAINT FK_ImageTags_Tags FOREIGN KEY (TagId) REFERENCES dbo.Tags (TagId) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ImageTags_TagId' AND object_id = OBJECT_ID(N'dbo.ImageTags'))
    CREATE INDEX IX_ImageTags_TagId ON dbo.ImageTags (TagId);
GO

/* ---------- 4. 收藏 ---------- */
IF OBJECT_ID(N'dbo.Favorites', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Favorites
    (
        ImageId INT           NOT NULL CONSTRAINT PK_Favorites PRIMARY KEY,
        AddedAt DATETIME2(0)  NOT NULL CONSTRAINT DF_Favorites_AddedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT FK_Favorites_ImageIndex FOREIGN KEY (ImageId) REFERENCES dbo.ImageIndex (ImageId) ON DELETE CASCADE
    );
END
GO

/* ---------- 5. 浏览历史 ---------- */
IF OBJECT_ID(N'dbo.BrowseHistory', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BrowseHistory
    (
        HistoryId INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_BrowseHistory PRIMARY KEY,
        ImageId   INT                NOT NULL,
        ViewedAt  DATETIME2(0)       NOT NULL CONSTRAINT DF_BrowseHistory_ViewedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT FK_BrowseHistory_ImageIndex FOREIGN KEY (ImageId) REFERENCES dbo.ImageIndex (ImageId) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BrowseHistory_ViewedAt' AND object_id = OBJECT_ID(N'dbo.BrowseHistory'))
    CREATE INDEX IX_BrowseHistory_ViewedAt ON dbo.BrowseHistory (ViewedAt DESC);
GO

/* ---------- 6. 应用设置（键值） ---------- */
IF OBJECT_ID(N'dbo.AppSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppSettings
    (
        SettingKey   NVARCHAR(100) NOT NULL CONSTRAINT PK_AppSettings PRIMARY KEY,
        SettingValue NVARCHAR(500) NULL
    );
END
GO

/* ---------- 7. 最近打开的文件夹 ---------- */
IF OBJECT_ID(N'dbo.RecentFolders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RecentFolders
    (
        FolderPath   NVARCHAR(450) NOT NULL CONSTRAINT PK_RecentFolders PRIMARY KEY,
        LastOpenedAt DATETIME2(0)  NOT NULL CONSTRAINT DF_RecentFolders_LastOpenedAt DEFAULT (SYSDATETIME())
    );
END
GO
