/* =====================================================================
   01_indexes.sql
   Purpose  : Clustered vs non-clustered indexes, covering index, composite
              column order, filtered index, and why an index is NOT used.
   Handbook : §15.1
   Run      : against the ShopFlow database after the API has created and
              seeded it.
   ===================================================================== */
USE ShopFlow;
GO

/* ---- 1. Clustered vs non-clustered --------------------------------------
   Clustered index    : the table's rows ARE stored in key order. Only one per table.
                        EF Core makes the primary key (Id) clustered by default.
   Non-clustered index: a separate sorted structure holding key columns + a pointer
                        to the row (the clustering key). Many per table.
   Key lookup         : when a non-clustered index lacks a column the query needs,
                        SQL Server jumps to the clustered index per row (expensive).
   Note: Id is a GUID, so inserts land at random places (page splits). That is a
   known trade-off; sequential GUIDs or an int identity avoid it.
   ------------------------------------------------------------------------- */

-- Shows which indexes exist on the main tables and whether each is clustered.
SELECT OBJECT_NAME(i.object_id) AS TableName, i.name AS IndexName, i.type_desc, i.is_unique, i.has_filter
FROM sys.indexes AS i
WHERE OBJECT_NAME(i.object_id) IN (N'Users', N'Products', N'Orders', N'OrderItems')
ORDER BY TableName, i.type_desc;
GO

/* ---- 2. Covering index ---------------------------------------------------
   A covering index contains every column the query touches, so no key lookup is needed.
   Key columns (CustomerId, CreatedAtUtc) are used for seek/sort; INCLUDE columns are
   only stored at the leaf level to satisfy SELECT.
   ------------------------------------------------------------------------- */
DROP INDEX IF EXISTS IX_Orders_CustomerId_CreatedAtUtc_Covering ON dbo.Orders;
GO
CREATE NONCLUSTERED INDEX IX_Orders_CustomerId_CreatedAtUtc_Covering
    ON dbo.Orders (CustomerId, CreatedAtUtc DESC)
    INCLUDE (Total_Amount, Status);
GO

SET STATISTICS IO ON;
GO
-- Covered query: look at the actual plan, you should see an Index Seek and NO Key Lookup.
DECLARE @CustomerId UNIQUEIDENTIFIER = (SELECT TOP (1) CustomerId FROM dbo.Orders);
SELECT TOP (20) CreatedAtUtc, Total_Amount, Status
FROM dbo.Orders
WHERE CustomerId = @CustomerId
ORDER BY CreatedAtUtc DESC;
GO

-- NOT covered: OrderNumber and PaymentReference are not in the index, so each row needs a Key Lookup.
DECLARE @CustomerId UNIQUEIDENTIFIER = (SELECT TOP (1) CustomerId FROM dbo.Orders);
SELECT TOP (20) OrderNumber, PaymentReference, CreatedAtUtc, Total_Amount
FROM dbo.Orders
WHERE CustomerId = @CustomerId
ORDER BY CreatedAtUtc DESC;
GO

/* ---- 3. Composite index column order -------------------------------------
   Rule of thumb: equality columns first, then range/sort columns. The index is sorted by
   the first column, then the second within it, etc. A query can only SEEK on a leftmost
   prefix of the key.
   ------------------------------------------------------------------------- */

-- Seek on both key columns (equality on 1st, range on 2nd): efficient.
DECLARE @CustomerId UNIQUEIDENTIFIER = (SELECT TOP (1) CustomerId FROM dbo.Orders);
SELECT CreatedAtUtc, Total_Amount, Status
FROM dbo.Orders
WHERE CustomerId = @CustomerId AND CreatedAtUtc >= DATEADD(DAY, -30, SYSDATETIMEOFFSET());
GO

-- Seek on the leftmost column only: still uses the index.
DECLARE @CustomerId UNIQUEIDENTIFIER = (SELECT TOP (1) CustomerId FROM dbo.Orders);
SELECT CreatedAtUtc, Total_Amount, Status FROM dbo.Orders WHERE CustomerId = @CustomerId;
GO

-- Filter only on the SECOND column: cannot seek (leftmost prefix missing). Expect a scan
-- of the covering index or the clustered index instead.
SELECT CustomerId, Total_Amount, Status
FROM dbo.Orders
WHERE CreatedAtUtc >= DATEADD(DAY, -30, SYSDATETIMEOFFSET());
GO

/* ---- 4. Filtered index ---------------------------------------------------
   Indexes only the rows matching a predicate: smaller, cheaper to maintain.
   Products are soft-deleted (IsDeleted), so most queries want only IsDeleted = 0.
   Filtered unique index also enforces "SKU unique among live products".
   The query must contain the same predicate (IsDeleted = 0) for the optimizer to use it.
   ------------------------------------------------------------------------- */
DROP INDEX IF EXISTS IX_Products_Sku_Active ON dbo.Products;
GO
CREATE NONCLUSTERED INDEX IX_Products_Sku_Active
    ON dbo.Products (Sku)
    INCLUDE (Name, Price_Amount, StockQuantity)
    WHERE IsDeleted = 0;
GO

-- Uses the filtered index because the predicate matches IsDeleted = 0.
SELECT Sku, Name, Price_Amount, StockQuantity
FROM dbo.Products
WHERE Sku = N'SKU-001' AND IsDeleted = 0;
GO

/* ---- 5. Why an index is NOT used (and the sargable fix) ------------------
   "Sargable" = Search ARGument ABLE: the predicate lets the engine seek in the index.
   Wrapping the COLUMN in a function/expression, implicit conversion of the column, or a
   leading wildcard forces a scan.
   Helper index for these demos: Orders(PlacedAtUtc).
   ------------------------------------------------------------------------- */
DROP INDEX IF EXISTS IX_Orders_PlacedAtUtc ON dbo.Orders;
GO
CREATE NONCLUSTERED INDEX IX_Orders_PlacedAtUtc ON dbo.Orders (PlacedAtUtc) INCLUDE (Total_Amount);
GO
DROP INDEX IF EXISTS IX_Users_Email ON dbo.Users;
GO
-- Skip creating if EF already made a unique index on Email (name unknown); this one is for the demo only.
CREATE NONCLUSTERED INDEX IX_Users_Email ON dbo.Users (Email);
GO

-- 5a. BAD: function on the column (YEAR(...)) -> index scan, function runs for every row.
SELECT SUM(Total_Amount) AS Revenue FROM dbo.Orders WHERE YEAR(PlacedAtUtc) = 2025;
GO
-- 5a. GOOD: range on the bare column -> index seek.
SELECT SUM(Total_Amount) AS Revenue
FROM dbo.Orders
WHERE PlacedAtUtc >= '2025-01-01' AND PlacedAtUtc < '2026-01-01';
GO

-- 5b. BAD: function on the column (LOWER) -> scan. (Default collation is already case-insensitive, so LOWER is unnecessary too.)
SELECT Id, Email FROM dbo.Users WHERE LOWER(Email) = N'admin@shopflow.local';
GO
-- 5b. GOOD: compare the bare column (case-insensitive collation handles case).
SELECT Id, Email FROM dbo.Users WHERE Email = N'admin@shopflow.local';
GO

-- 5c. BAD: implicit conversion. Email is nvarchar; comparing to a VARCHAR literal/parameter is
-- fine (varchar converts to nvarchar). The reverse is the problem: a varchar column compared to an
-- NVARCHAR value converts the COLUMN. Check the plan for a CONVERT_IMPLICIT warning on any such query.
-- Example below shows the correct typed parameter; mismatched types are what to look for:
DECLARE @Email NVARCHAR(256) = N'admin@shopflow.local';
SELECT Id FROM dbo.Users WHERE Email = @Email;   -- types match: seek
GO
-- Find implicit-conversion warnings in cached plans (a quick audit query).
SELECT TOP (20) qs.execution_count, st.text
FROM sys.dm_exec_query_stats AS qs
CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) AS st
CROSS APPLY sys.dm_exec_query_plan(qs.plan_handle) AS qp
WHERE CAST(qp.query_plan AS NVARCHAR(MAX)) LIKE N'%CONVERT_IMPLICIT%'
ORDER BY qs.execution_count DESC;
GO

-- 5d. BAD: leading wildcard -> cannot seek, must scan every Name.
SELECT Id, Name FROM dbo.Products WHERE Name LIKE N'%phone%';
GO
-- 5d. GOOD: trailing wildcard only (prefix search) -> seek on a Name index.
-- For real "contains" search use Full-Text Search (CONTAINS) instead.
SELECT Id, Name FROM dbo.Products WHERE Name LIKE N'Phone%';
GO

-- 5e. BAD: arithmetic on the column.   GOOD: move the arithmetic to the constant side.
SELECT Id FROM dbo.Products WHERE StockQuantity * 2 > 100;
SELECT Id FROM dbo.Products WHERE StockQuantity > 50;
GO

SET STATISTICS IO OFF;
GO
