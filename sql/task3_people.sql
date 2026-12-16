-- Задача 3 (самодостаточный скрипт): представление dbo.People + алфавитная выборка.
-- ЕСЛИ ПРОБЛЕМЫ С GO МОЖНО ВЫПОЛНЯТЬ ПО ОДИНОЧКЕ бобер не любит GO

SET NOCOUNT ON;
GO

-- Таблица преподавателей
IF OBJECT_ID(N'dbo.Teachers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Teachers
    (
        [Id]        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Teachers PRIMARY KEY, -- ключ
        [FirstName] NVARCHAR(255)     NOT NULL,                                     -- имя
        [MiddleName] NVARCHAR(1024)   NOT NULL,                                     -- фамилия
        [LastName]  NVARCHAR(1024)    NULL                                          -- отчество
    );
END;
GO

-- Таблица студентов
IF OBJECT_ID(N'dbo.Students', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Students
    (
        [Id]        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Students PRIMARY KEY, -- ключ
        [FirstName] NVARCHAR(255)     NOT NULL,                                     -- имя
        [MiddleName] NVARCHAR(1024)   NOT NULL,                                     -- фамилия
        [LastName]  NVARCHAR(1024)    NULL                                          -- отчество
    );
END;
GO

-- Демо данные: 3 преподавателя (у Ветрова отчество NULL).
IF NOT EXISTS (SELECT 1 FROM dbo.Teachers)
BEGIN
    SET IDENTITY_INSERT dbo.Teachers ON;

    INSERT INTO dbo.Teachers ([Id], [FirstName], [MiddleName], [LastName])
    VALUES
        (1, N'Анна',   N'Абрамова', N'Сергеевна'),
        (2, N'Борис',  N'Борисов',  N'Петрович'),
        (3, N'Виктор', N'Ветров',   NULL);

    SET IDENTITY_INSERT dbo.Teachers OFF;
END;
GO

-- Демо данные: 4 студента (у Егоровой отчество — строка из пробелов).
IF NOT EXISTS (SELECT 1 FROM dbo.Students)
BEGIN
    SET IDENTITY_INSERT dbo.Students ON;

    INSERT INTO dbo.Students ([Id], [FirstName], [MiddleName], [LastName])
    VALUES
        (1, N'Галина', N'Дроздова', N'Ивановна'),
        (2, N'Елена',  N'Егорова',  N'   '),
        (3, N'Жанна',  N'Жукова',   N'Олеговна'),
        (4, N'Захар',  N'Зайцев',   N'Дмитриевич');

    SET IDENTITY_INSERT dbo.Students OFF;
END;
GO

-- Представление People: «Фамилия Имя Отчество» или «Фамилия Имя», если отчества нет.
CREATE OR ALTER VIEW dbo.People
AS
SELECT
    LTRIM(RTRIM(t.MiddleName)) + N' ' + LTRIM(RTRIM(t.FirstName))
    + CASE
          WHEN t.LastName IS NOT NULL AND LTRIM(RTRIM(t.LastName)) <> N''
              THEN N' ' + LTRIM(RTRIM(t.LastName))
          ELSE N''
      END AS FullName
FROM dbo.Teachers AS t
UNION ALL
SELECT
    LTRIM(RTRIM(s.MiddleName)) + N' ' + LTRIM(RTRIM(s.FirstName))
    + CASE
          WHEN s.LastName IS NOT NULL AND LTRIM(RTRIM(s.LastName)) <> N''
              THEN N' ' + LTRIM(RTRIM(s.LastName))
          ELSE N''
      END AS FullName
FROM dbo.Students AS s;
GO

-- Вывод из представления
SELECT FullName
FROM dbo.People
ORDER BY FullName COLLATE Cyrillic_General_CI_AS;
