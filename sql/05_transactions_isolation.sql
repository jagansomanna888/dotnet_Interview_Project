/* =====================================================================
   05_transactions_isolation.sql
   Purpose  : Transactions, TRY/CATCH, atomic stock update, isolation levels,
              READ_COMMITTED_SNAPSHOT, NOLOCK, deadlocks.
   Handbook : §15.5, §20.3
   Run      : against the ShopFlow database after the API has created and
              seeded it.
   ===================================================================== */
USE ShopFlow;
GO

-- 1. Transaction with TRY/CATCH. XACT_ABORT ON rolls back the whole transaction on most runtime errors.
--    This demo changes a price and then rolls back, so data stays unchanged.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRAN;
        UPDATE dbo.Products SET Price_Amount = Price_Amount + 1 WHERE IsDeleted = 0;
        -- Simulated failure: divide by zero jumps to CATCH.
        DECLARE @x INT = 1 / 0;
    COMMIT TRAN;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;   -- always check @@TRANCOUNT before rolling back
    SELECT ERROR_NUMBER() AS ErrNo, ERROR_MESSAGE() AS ErrMsg;   -- real code: log, then THROW; to re-raise
END CATCH;
GO

-- 2. Atomic stock decrement (Handbook §20.3 - last item race).
--    ONE statement checks AND updates, so two concurrent buyers cannot both take the last unit.
--    The check-then-update version (SELECT stock, then UPDATE) has a race window between the two statements.
DECLARE @id UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.Products WHERE IsDeleted = 0 AND StockQuantity > 0);
BEGIN TRAN;
    UPDATE dbo.Products
    SET StockQuantity = StockQuantity - 1
    WHERE Id = @id AND StockQuantity > 0;

    IF @@ROWCOUNT = 0
        PRINT 'Out of stock: nobody was updated, tell the caller (HTTP 409/422).';
    ELSE
        PRINT 'Stock reserved.';
ROLLBACK TRAN;   -- demo only; use COMMIT in real code
GO
-- In EF Core the same idea is: ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - 1))
-- filtered by StockQuantity > 0, then check the affected row count (or use RowVersion optimistic concurrency, §14.7).

/* 3. Isolation levels (what reads are allowed to see)
   +---------------------+-------------+-----------------------+-------------+--------------------------+
   | Level               | Dirty read  | Non-repeatable read   | Phantom     | Notes                    |
   +---------------------+-------------+-----------------------+-------------+--------------------------+
   | READ UNCOMMITTED    | possible    | possible              | possible    | = NOLOCK, avoid          |
   | READ COMMITTED      | no          | possible              | possible    | DEFAULT (locking)        |
   | READ COMMITTED +    | no          | possible              | possible    | row versions, readers do |
   |  RCSI (snapshot)    |             |                       |             | not block writers        |
   | REPEATABLE READ     | no          | no                    | possible    | holds shared locks       |
   | SNAPSHOT            | no          | no                    | no          | needs ALLOW_SNAPSHOT_... |
   | SERIALIZABLE        | no          | no                    | no          | range locks, most blocking|
   +---------------------+-------------+-----------------------+-------------+--------------------------+
   Dirty read = reading uncommitted data. Non-repeatable = same row read twice gives different values.
   Phantom = same query twice returns different SET of rows. */

-- Show the current session's isolation level.
SELECT CASE transaction_isolation_level WHEN 1 THEN 'READ UNCOMMITTED' WHEN 2 THEN 'READ COMMITTED'
       WHEN 3 THEN 'REPEATABLE READ' WHEN 4 THEN 'SERIALIZABLE' WHEN 5 THEN 'SNAPSHOT' END AS CurrentLevel
FROM sys.dm_exec_sessions WHERE session_id = @@SPID;
GO

-- Demo statements: change level per session; it stays until changed or the connection closes.
SET TRANSACTION ISOLATION LEVEL REPEATABLE READ;
BEGIN TRAN;
    SELECT COUNT(*) FROM dbo.Products;     -- shared locks are kept until COMMIT
ROLLBACK TRAN;
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;   -- back to the default
GO

SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
BEGIN TRAN;
    SELECT COUNT(*) FROM dbo.Products WHERE Category = N'Electronics';  -- range lock blocks inserts into that range
ROLLBACK TRAN;
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
GO

/* Two-window demo for blocking (run each part in a SEPARATE query window):
   Window A:  BEGIN TRAN; UPDATE dbo.Products SET Name = Name WHERE Sku = N'SKU-001';   -- do not commit yet
   Window B:  SELECT * FROM dbo.Products WHERE Sku = N'SKU-001';      -- waits (blocked) under READ COMMITTED
   Window A:  ROLLBACK TRAN;                                          -- B continues
   With READ_COMMITTED_SNAPSHOT ON, B returns immediately with the last committed value. */

-- 4. READ_COMMITTED_SNAPSHOT (RCSI): readers use row versions stored in tempdb instead of shared locks.
--    Azure SQL Database has it ON by default; on-prem and Docker it is OFF. Needs exclusive access to switch.
--    Uncomment to enable (ROLLBACK IMMEDIATE kicks out other connections, so do it on a dev box only):
-- ALTER DATABASE ShopFlow SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
SELECT name, is_read_committed_snapshot_on, snapshot_isolation_state_desc FROM sys.databases WHERE name = N'ShopFlow';
GO

-- 5. NOLOCK warning: WITH (NOLOCK) = READ UNCOMMITTED. It can return uncommitted rows that later roll back,
--    skip rows, or read the same row twice during page splits. It is NOT a free performance switch.
--    Prefer RCSI. Only acceptable for rough, non-critical estimates.
SELECT COUNT(*) AS ApproxOrders FROM dbo.Orders WITH (NOLOCK);
GO

/* 6. Deadlock
   Two sessions each hold a lock the other needs:
     Session 1: UPDATE Orders (locks order row)   then UPDATE Products (waits for session 2)
     Session 2: UPDATE Products (locks product)   then UPDATE Orders   (waits for session 1)
   SQL Server detects the cycle, kills the cheaper transaction (the "victim", error 1205), and the other proceeds.
   Prevention: touch tables/rows in the SAME order everywhere, keep transactions short, use proper indexes
   (fewer locks), use RCSI, and RETRY on error 1205 in application code (e.g. Polly). */

-- Retry-friendly pattern: set lower deadlock priority for a low-value background job so it becomes the victim.
SET DEADLOCK_PRIORITY LOW;
SET DEADLOCK_PRIORITY NORMAL;
GO

-- Find recent deadlocks in the built-in system_health Extended Events session.
SELECT TOP (5) CAST(xet.target_data AS XML) AS SystemHealthTarget
FROM sys.dm_xe_session_targets AS xet
JOIN sys.dm_xe_sessions AS xe ON xe.address = xet.event_session_address
WHERE xe.name = N'system_health' AND xet.target_name = N'ring_buffer';
GO
