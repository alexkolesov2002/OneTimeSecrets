-- Задача 2 (самодостаточный скрипт): сколько потратил в 2005 году каждый член семьи.
-- ЕСЛИ ПРОБЛЕМЫ С GO МОЖНО ВЫПОЛНЯТЬ ПО ОДИНОЧКЕ бобер не любит GO

SET NOCOUNT ON;
GO

-- Таблица членов семьи
IF OBJECT_ID(N'dbo.FamilyMembers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.FamilyMembers
    (
        [Id]       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_FamilyMembers PRIMARY KEY, -- ключ
        [Status]   NVARCHAR(255)     NOT NULL,                                         -- статус
        [Name]     NVARCHAR(1024)    NOT NULL,                                         -- имя
        [Birthday] DATETIME          NOT NULL                                          -- день рождения
    );
END;
GO

-- Таблица покупок
IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payments
    (
        [Id]             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY, -- ключ
        [FamilyMemberId] INT               NOT NULL,                                     -- внешний ключ на FamilyMembers
        [Amount]         INT               NOT NULL,                                     -- количество купленного товара
        [UnitPrice]      INT               NOT NULL,                                     -- цена за единицу товара
        [Date]           DATETIME          NOT NULL,                                     -- дата покупки
        CONSTRAINT FK_Payments_FamilyMembers FOREIGN KEY ([FamilyMemberId])
            REFERENCES dbo.FamilyMembers ([Id])
    );
END;
GO

-- Индекс под фильтр по члену семьи и периоду (полуоткрытый диапазон дат).
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Payments_FamilyMemberId_Date'
      AND object_id = OBJECT_ID(N'dbo.Payments')
)
BEGIN
    CREATE INDEX IX_Payments_FamilyMemberId_Date
        ON dbo.Payments ([FamilyMemberId], [Date]);
END;
GO

-- Демо данные: 5 членов семьи.
IF NOT EXISTS (SELECT 1 FROM dbo.FamilyMembers)
BEGIN
    SET IDENTITY_INSERT dbo.FamilyMembers ON;

    INSERT INTO dbo.FamilyMembers ([Id], [Status], [Name], [Birthday])
    VALUES
        (1, N'Active', N'Иванов Иван Петрович',       '19800515'),
        (2, N'Active', N'Петрова Мария Сергеевна',    '19870322'),
        (3, N'Active', N'Сидоров Пётр Андреевич',     '19781103'),
        (4, N'Active', N'Кузнецова Ольга Дмитриевна', '19910907'),
        (5, N'Active', N'Смирнов Алексей Николаевич', '19750418');

    SET IDENTITY_INSERT dbo.FamilyMembers OFF;
END;
GO

-- Демо данные: 8 покупок.
--   Иванов:   3*1200 + 2*850 + 1*200 = 5500 (границы 2005 года включены)
--   Петрова:  5*300 + 1*4500 = 6000
--   Сидоров:  только 31.12.2004 и 01.01.2006 — в 2005 ничего
--   Кузнецова: покупка 2005 года с Amount = 0 — итог 0, в выборку не попадает
--   Смирнов:  покупок нет вообще
IF NOT EXISTS (SELECT 1 FROM dbo.Payments)
BEGIN
    SET IDENTITY_INSERT dbo.Payments ON;

    INSERT INTO dbo.Payments ([Id], [FamilyMemberId], [Amount], [UnitPrice], [Date])
    VALUES
        (1, 1, 3, 1200, '2005-01-01T00:00:00'),
        (2, 1, 2,  850, '2005-07-22T12:30:00'),
        (3, 1, 1,  200, '2005-12-31T23:59:59'),
        (4, 2, 5,  300, '2005-03-05T10:15:00'),
        (5, 2, 1, 4500, '2005-11-30T18:45:00'),
        (6, 3, 2,  700, '2004-12-31T23:59:59'),
        (7, 3, 4, 1000, '2006-01-01T00:00:00'),
        (8, 4, 0, 1000, '2005-05-05T09:00:00');

    SET IDENTITY_INSERT dbo.Payments OFF;
END;
GO

-- Итоговая выборка.

SELECT
    fm.[Id] AS [Id],
    fm.[Name] AS [Name],
    SUM(CAST(p.[Amount] AS BIGINT) * p.[UnitPrice]) AS [TotalSpent]
FROM dbo.FamilyMembers AS fm
INNER JOIN dbo.Payments AS p
    ON p.[FamilyMemberId] = fm.[Id]
WHERE p.[Date] >= '20050101'
  AND p.[Date] <  '20060101'
GROUP BY fm.[Id], fm.[Name]
HAVING SUM(CAST(p.[Amount] AS BIGINT) * p.[UnitPrice]) > 0
ORDER BY fm.[Name];
