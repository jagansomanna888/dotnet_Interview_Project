/* =====================================================================
   06_query_tuning.sql
   Purpose  : Measuring and tuning queries: STATISTICS IO/TIME, plans, Query Store,
              missing-index DMVs, blocking, parameter sniffing, set-based vs cursor.
   Handbook : §15.6
   Run      : against the ShopFlow database after the API has created and
              seeded it.
   ===================================================================== */
USE ShopFlow;
GO

-- 1. SET STATISTICS IO/TIME: IO shows logical reads per table (lower = better); TIME shows CPU/elapsed ms.
SET STATISTICS IO ON;
SET STATISTICS TIME ON;
GO
SELECT o.OrderNumber, u.FullName, o.Total_Amount
FROM dbo.Orders AS o JOIN dbo.Users AS u ON u.Id = o.CustomerId
WHERE o.Status = N'Paid';
GO
SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;
GO

/* 2. Reading the ACTUAL execution plan (SSMS/Azure Data Studio: Ctrl+M, then run the query)
   - Fat arrows = many rows. Compare "estimated" vs "actual" rows; big gaps mean stale statistics or sniffing.
   - Index Seek (good, targeted)  vs  Index/Table Scan (reads everything).
   - Key Lookup per row  -> consider adding INCLUDE columns (see 01_indexes.sql).
   - Yellow warning triangle: implicit conversion, spill to tempdb, missing statistics.
   - Sort/Hash Match with high cost -> maybe an index could provide the order.
   Text alternative: SET SHOWPLAN_XML ON shows the estimated plan without running the query. */

-- 3. Query Store: built-in history of queries, plans and runtime stats (ON by default for new SQL Server 2022 databases).
ALTER DATABASE ShopFlow SET QUERY_STORE = ON;
GO
-- Top 10 queries by total CPU time.
SELECT TOP (10) qt.query_sql_text,
       SUM(rs.count_executions) AS Executions,
       SUM(rs.avg_cpu_time * rs.count_executions) / 1000.0 AS TotalCpuMs
FROM sys.query_store_query_text AS qt
JOIN sys.query_store_query AS q ON q.query_text_id = qt.query_text_id
JOIN sys.query_store_plan AS p ON p.query_id = q.query_id
JOIN sys.query_store_runtime_stats AS rs ON rs.plan_id = p.plan_id
GROUP BY qt.query_sql_text
ORDER BY TotalCpuMs DESC;
GO
-- Queries that have more than one plan (candidates for plan regression / parameter sniffing).
SELECT q.query_id, COUNT(DISTINCT p.plan_id) AS PlanCount
FROM sys.query_store_query AS q JOIN sys.query_store_plan AS p ON p.query_id = q.query_id
GROUP BY q.query_id HAVING COUNT(DISTINCT p.plan_id) > 1;
GO

-- 4. Missing-index DMVs: suggestions collected since the last restart. Treat them as hints, not orders
--    (they ignore write cost and overlap). Review before creating.
SELECT TOP (10)
       OBJECT_NAME(mid.object_id) AS TableName,
       mid.equality_columns, mid.inequality_columns, mid.included_columns,
       migs.user_seeks, migs.avg_total_user_cost * migs.avg_user_impact * (migs.user_seeks + migs.user_scans) AS Score
FROM sys.dm_db_missing_index_details AS mid
JOIN sys.dm_db_missing_index_groups AS mig ON mig.index_handle = mid.index_handle
JOIN sys.dm_db_missing_index_group_stats AS migs ON migs.group_handle = mig.index_group_handle
WHERE mid.database_id = DB_ID()
ORDER BY Score DESC;
GO

-- Unused indexes (written but never read): candidates to drop.
SELECT OBJECT_NAME(i.object_id) AS TableName, i.name AS IndexName, s.user_updates, s.user_seeks, s.user_scans, s.user_lookups
FROM sys.indexes AS i
LEFT JOIN sys.dm_db_index_usage_stats AS s ON s.object_id = i.object_id AND s.index_id = i.index_id AND s.database_id = DB_ID()
WHERE OBJECTPROPERTY(i.object_id, 'IsUserTable') = 1 AND i.type_desc = N'NONCLUSTERED' AND i.is_primary_key = 0
ORDER BY s.user_updates DESC;
GO

-- 5. Who is blocked and by whom (run while another session holds a lock; see 05_transactions_isolation.sql).
SELECT r.session_id, r.blocking_session_id, r.wait_type, r.wait_time AS WaitMs, r.status, DB_NAME(r.database_id) AS DbName,
       SUBSTRING(t.text, (r.statement_start_offset / 2) + 1,
                 ((CASE r.statement_end_offset WHEN -1 THEN DATALENGTH(t.text) ELSE r.statement_end_offset END - r.statement_start_offset) / 2) + 1) AS RunningStatement
FROM sys.dm_exec_requests AS r
CROSS APPLY sys.dm_exec_sql_text(r.sql_handle) AS t
WHERE r.blocking_session_id <> 0;
GO

/* 6. Parameter sniffing
   The first time a parameterised query/procedure compiles, SQL Server "sniffs" the parameter values and
   caches a plan for them. If the data is skewed (e.g. one customer has 50,000 orders, most have 3), the plan
   good for the first value (e.g. a scan) is bad for the others (a seek would do), or the other way round.
   Fixes (pick the lightest that works):
     OPTION (RECOMPILE)            - new plan every execution; best for rarely-run or very skewed queries.
     OPTION (OPTIMIZE FOR (@p = x))- build the plan for a typical value.
     OPTION (OPTIMIZE FOR UNKNOWN) - use average density statistics, not the sniffed value.
     Query Store plan forcing, or splitting into two procedures for the hot/cold cases.
   EF Core note: parameterised queries are sniffed too. */
DROP PROCEDURE IF EXISTS dbo.GetOrdersByCustomer_Sniffing;
GO
CREATE PROCEDURE dbo.GetOrdersByCustomer_Sniffing @CustomerId UNIQUEIDENTIFIER
AS
    SELECT OrderNumber, Status, Total_Amount FROM dbo.Orders WHERE CustomerId = @CustomerId
    OPTION (RECOMPILE);    -- swap for OPTION (OPTIMIZE FOR UNKNOWN) to compare the plans
GO
DECLARE @c UNIQUEIDENTIFIER = (SELECT TOP (1) CustomerId FROM dbo.Orders);
EXEC dbo.GetOrdersByCustomer_Sniffing @CustomerId = @c;
GO

-- 7a. Cursor version (row by row, slow): adds 10% to every active product price using a loop.
--     Wrapped in a transaction that is rolled back, so data is not changed.
BEGIN TRAN;
DECLARE @id UNIQUEIDENTIFIER, @price DECIMAL(18,2);
DECLARE price_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT Id, Price_Amount FROM dbo.Products WHERE IsDeleted = 0;
OPEN price_cursor;
FETCH NEXT FROM price_cursor INTO @id, @price;
WHILE @@FETCH_STATUS = 0
BEGIN
    UPDATE dbo.Products SET Price_Amount = @price * 1.10 WHERE Id = @id;   -- one UPDATE statement per row
    FETCH NEXT FROM price_cursor INTO @id, @price;
END;
CLOSE price_cursor;
DEALLOCATE price_cursor;
ROLLBACK TRAN;
GO

-- 7b. Set-based version: ONE statement, the engine optimises the whole set. Almost always the right answer.
BEGIN TRAN;
UPDATE dbo.Products SET Price_Amount = Price_Amount * 1.10 WHERE IsDeleted = 0;
ROLLBACK TRAN;
GO
