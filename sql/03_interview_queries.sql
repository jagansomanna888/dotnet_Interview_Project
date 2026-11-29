/* =====================================================================
   03_interview_queries.sql
   Purpose  : Classic SQL interview questions answered on ShopFlow data.
   Handbook : §15.3
   Run      : against the ShopFlow database after the API has created and
              seeded it.
   ===================================================================== */
USE ShopFlow;
GO

-- 1a. Second highest order total, subquery version. Works anywhere; MAX of everything below the MAX.
SELECT MAX(Total_Amount) AS SecondHighest
FROM dbo.Orders
WHERE Total_Amount < (SELECT MAX(Total_Amount) FROM dbo.Orders);
GO

-- 1b. Nth highest with DENSE_RANK (change @N). Ties share a rank, so "2nd highest" means 2nd distinct value.
DECLARE @N INT = 2;
SELECT DISTINCT Total_Amount AS NthHighest
FROM (SELECT Total_Amount, DENSE_RANK() OVER (ORDER BY Total_Amount DESC) AS rnk FROM dbo.Orders) AS x
WHERE rnk = @N;
GO

-- 1c. Nth highest with OFFSET/FETCH over distinct values (@N = 2 -> skip 1).
DECLARE @N INT = 2;
SELECT DISTINCT Total_Amount
FROM dbo.Orders
GROUP BY Total_Amount
ORDER BY Total_Amount DESC
OFFSET @N - 1 ROWS FETCH NEXT 1 ROWS ONLY;
GO

-- 2. Find duplicates: GROUP BY + HAVING COUNT(*) > 1. Here: duplicate product names (normally none).
SELECT Name, COUNT(*) AS Occurrences
FROM dbo.Products
GROUP BY Name
HAVING COUNT(*) > 1;
GO

-- 3. Delete duplicates but keep the lowest Id, using CTE + ROW_NUMBER on a TEMP table (real tables untouched).
DROP TABLE IF EXISTS #Dup;
CREATE TABLE #Dup (Id INT IDENTITY(1,1) PRIMARY KEY, Email NVARCHAR(100) NOT NULL);
INSERT INTO #Dup (Email) VALUES (N'a@x.com'), (N'b@x.com'), (N'a@x.com'), (N'c@x.com'), (N'b@x.com'), (N'a@x.com');

-- Rows numbered 2,3,... inside each Email group are the extras; deleting through the CTE deletes from #Dup.
WITH Numbered AS (
    SELECT Id, ROW_NUMBER() OVER (PARTITION BY Email ORDER BY Id) AS rn FROM #Dup
)
DELETE FROM Numbered WHERE rn > 1;

SELECT * FROM #Dup ORDER BY Id;   -- expect Ids 1, 2, 4
DROP TABLE #Dup;
GO

-- 4. Running total of revenue per day (window SUM with ORDER BY; ROWS frame avoids the slow default RANGE frame).
SELECT CAST(PlacedAtUtc AS DATE) AS OrderDate,
       SUM(Total_Amount) AS DayTotal,
       SUM(SUM(Total_Amount)) OVER (ORDER BY CAST(PlacedAtUtc AS DATE) ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS RunningTotal
FROM dbo.Orders
WHERE PlacedAtUtc IS NOT NULL
GROUP BY CAST(PlacedAtUtc AS DATE)
ORDER BY OrderDate;
GO

-- 5. ROW_NUMBER vs RANK vs DENSE_RANK with ties. Values 100,100,90,80: see how each numbers the tie.
--    ROW_NUMBER: 1,2,3,4 (always unique) | RANK: 1,1,3,4 (gap after tie) | DENSE_RANK: 1,1,2,3 (no gap)
SELECT v AS Amount,
       ROW_NUMBER() OVER (ORDER BY v DESC) AS RowNum,
       RANK()       OVER (ORDER BY v DESC) AS Rnk,
       DENSE_RANK() OVER (ORDER BY v DESC) AS DenseRnk
FROM (VALUES (100), (100), (90), (80)) AS t(v);
GO

-- 6. WHERE vs HAVING: WHERE filters rows BEFORE grouping (cannot use aggregates); HAVING filters groups AFTER.
SELECT CustomerId, COUNT(*) AS OrderCount, SUM(Total_Amount) AS Spent
FROM dbo.Orders
WHERE Status <> N'Cancelled'          -- row filter
GROUP BY CustomerId
HAVING SUM(Total_Amount) > 1000;      -- group filter
GO

-- 7. UNION vs UNION ALL: UNION removes duplicates (extra sort/hash); UNION ALL keeps all rows and is faster.
SELECT Region FROM dbo.Users
UNION
SELECT Region FROM dbo.Orders;        -- distinct regions only
SELECT Region FROM dbo.Users
UNION ALL
SELECT Region FROM dbo.Orders;        -- every row from both
GO

-- 8. DELETE vs TRUNCATE on a temp table.
--    DELETE: DML, row by row, logged per row, supports WHERE, fires triggers, keeps identity counter.
--    TRUNCATE: DDL-like, deallocates pages, no WHERE, resets identity, faster, needs ALTER permission,
--    cannot run on a table referenced by a foreign key.
DROP TABLE IF EXISTS #T;
CREATE TABLE #T (Id INT IDENTITY(1,1), Val INT);
INSERT INTO #T (Val) VALUES (1), (2), (3);
DELETE FROM #T;
INSERT INTO #T (Val) VALUES (4);
SELECT * FROM #T;                      -- Id = 4: identity kept counting after DELETE
TRUNCATE TABLE #T;
INSERT INTO #T (Val) VALUES (5);
SELECT * FROM #T;                      -- Id = 1: identity reset by TRUNCATE
DROP TABLE #T;
GO

-- 9. Top-N per group: top 3 most expensive products per category (ROW_NUMBER partitioned by group).
SELECT Category, Name, Price_Amount
FROM (
    SELECT Category, Name, Price_Amount,
           ROW_NUMBER() OVER (PARTITION BY Category ORDER BY Price_Amount DESC) AS rn
    FROM dbo.Products
    WHERE IsDeleted = 0
) AS x
WHERE rn <= 3
ORDER BY Category, Price_Amount DESC;
GO

-- 9b. Same with CROSS APPLY + TOP (often fast when an index on (Category, Price_Amount) exists).
SELECT c.Category, t.Name, t.Price_Amount
FROM (SELECT DISTINCT Category FROM dbo.Products WHERE IsDeleted = 0) AS c
CROSS APPLY (SELECT TOP (3) Name, Price_Amount FROM dbo.Products AS p
             WHERE p.Category = c.Category AND p.IsDeleted = 0 ORDER BY p.Price_Amount DESC) AS t;
GO

-- 10. PIVOT: monthly revenue as columns, one row per year.
SELECT [Year], [1] AS Jan, [2] AS Feb, [3] AS Mar, [4] AS Apr, [5] AS May, [6] AS Jun,
       [7] AS Jul, [8] AS Aug, [9] AS Sep, [10] AS Oct, [11] AS Nov, [12] AS Dec
FROM (
    SELECT YEAR(PlacedAtUtc) AS [Year], MONTH(PlacedAtUtc) AS [Month], Total_Amount
    FROM dbo.Orders WHERE PlacedAtUtc IS NOT NULL AND Status <> N'Cancelled'
) AS src
PIVOT (SUM(Total_Amount) FOR [Month] IN ([1],[2],[3],[4],[5],[6],[7],[8],[9],[10],[11],[12])) AS p
ORDER BY [Year];
GO

-- 10b. Same result without PIVOT (conditional aggregation); easier to extend and works in any database.
SELECT YEAR(PlacedAtUtc) AS [Year],
       SUM(CASE WHEN MONTH(PlacedAtUtc) = 1 THEN Total_Amount ELSE 0 END) AS Jan,
       SUM(CASE WHEN MONTH(PlacedAtUtc) = 2 THEN Total_Amount ELSE 0 END) AS Feb
       -- ...repeat for the other months
FROM dbo.Orders WHERE PlacedAtUtc IS NOT NULL AND Status <> N'Cancelled'
GROUP BY YEAR(PlacedAtUtc);
GO
