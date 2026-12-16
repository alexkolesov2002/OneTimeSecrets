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
