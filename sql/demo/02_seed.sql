IF NOT EXISTS (SELECT 1 FROM dbo.FamilyMembers)
BEGIN
    SET IDENTITY_INSERT dbo.FamilyMembers ON;

    INSERT INTO dbo.FamilyMembers (Id, Status, Name, Birthday)
    VALUES
        (1, N'Active', N'Иванов Иван Петрович',      '19800515'),
        (2, N'Active', N'Петрова Мария Сергеевна',   '19870322'),
        (3, N'Active', N'Сидоров Пётр Андреевич',    '19781103'),
        (4, N'Active', N'Кузнецова Ольга Дмитриевна','19910907'),
        (5, N'Active', N'Смирнов Алексей Николаевич','19750418');

    SET IDENTITY_INSERT dbo.FamilyMembers OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Payments)
BEGIN
    SET IDENTITY_INSERT dbo.Payments ON;

    INSERT INTO dbo.Payments (Id, FamilyMemberId, Amount, UnitPrice, [Date])
    VALUES
        -- Иванов: 3 * 1200 + 2 * 850 + 1 * 200 = 5500
        (1, 1, 3, 1200, '2005-01-01T00:00:00'),
        (2, 1, 2,  850, '2005-07-22T12:30:00'),
        (3, 1, 1,  200, '2005-12-31T23:59:59'),
        -- Петрова: 5 * 300 + 1 * 4500 = 6000
        (4, 2, 5,  300, '2005-03-05T10:15:00'),
        (5, 2, 1, 4500, '2005-11-30T18:45:00'),
        -- Сидоров: только 2004 и 2006, в 2005 ничего
        (6, 3, 2,  700, '2004-12-31T23:59:59'),
        (7, 3, 4, 1000, '2006-01-01T00:00:00'),
        -- Кузнецова: покупка 2005 года с Amount = 0, итог 0 и в выборку не попадает
        (8, 4, 0, 1000, '2005-05-05T09:00:00');
        -- Смирнов: покупок нет вообще

    SET IDENTITY_INSERT dbo.Payments OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Teachers)
BEGIN
    SET IDENTITY_INSERT dbo.Teachers ON;

    INSERT INTO dbo.Teachers (Id, FirstName, MiddleName, LastName)
    VALUES
        (1, N'Анна',   N'Абрамова', N'Сергеевна'),
        (2, N'Борис',  N'Борисов',  N'Петрович'),
        -- отчество отсутствует (NULL)
        (3, N'Виктор', N'Ветров',   NULL);

    SET IDENTITY_INSERT dbo.Teachers OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Students)
BEGIN
    SET IDENTITY_INSERT dbo.Students ON;

    INSERT INTO dbo.Students (Id, FirstName, MiddleName, LastName)
    VALUES
        (1, N'Галина', N'Дроздова', N'Ивановна'),
        -- отчество — строка из пробелов (должна считаться отсутствующей)
        (2, N'Елена',  N'Егорова',  N'   '),
        (3, N'Жанна',  N'Жукова',   N'Олеговна'),
        (4, N'Захар',  N'Зайцев',   N'Дмитриевич');

    SET IDENTITY_INSERT dbo.Students OFF;
END;
