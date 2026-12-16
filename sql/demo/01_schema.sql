IF OBJECT_ID(N'dbo.FamilyMembers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.FamilyMembers
    (
        Id       INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_FamilyMembers PRIMARY KEY,
        Status   NVARCHAR(255)  NOT NULL,
        Name     NVARCHAR(1024) NOT NULL,
        Birthday DATETIME        NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payments
    (
        Id             INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Payments PRIMARY KEY,
        FamilyMemberId INT NOT NULL,
        Amount         INT NOT NULL,   -- количество товара
        UnitPrice      INT NOT NULL,   -- цена за единицу
        [Date]         DATETIME NOT NULL,
        CONSTRAINT FK_Payments_FamilyMembers FOREIGN KEY (FamilyMemberId)
            REFERENCES dbo.FamilyMembers (Id)
    );
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Payments_FamilyMemberId_Date'
      AND object_id = OBJECT_ID(N'dbo.Payments')
)
BEGIN
    CREATE INDEX IX_Payments_FamilyMemberId_Date
        ON dbo.Payments (FamilyMemberId, [Date]);
END;

IF OBJECT_ID(N'dbo.Teachers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Teachers
    (
        Id         INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Teachers PRIMARY KEY,
        FirstName  NVARCHAR(255)  NOT NULL,
        MiddleName NVARCHAR(1024) NOT NULL,
        LastName   NVARCHAR(1024) NULL
    );
END;

IF OBJECT_ID(N'dbo.Students', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Students
    (
        Id         INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Students PRIMARY KEY,
        FirstName  NVARCHAR(255)  NOT NULL,
        MiddleName NVARCHAR(1024) NOT NULL,
        LastName   NVARCHAR(1024) NULL
    );
END;
