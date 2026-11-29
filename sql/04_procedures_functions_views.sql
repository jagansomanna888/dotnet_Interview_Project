/* =====================================================================
   04_procedures_functions_views.sql
   Purpose  : Stored procedure, scalar function, inline TVF and a view.
   Handbook : §15.4 (and §14.8 for calling the procedure via EF FromSql)
   Run      : against the ShopFlow database after the API has created and
              seeded it.

   Comparison
   +----------------+---------------------+----------------------+----------------------+
   |                | Stored procedure    | Function             | View                 |
   +----------------+---------------------+----------------------+----------------------+
   | Returns        | 0..n result sets,   | scalar value or a    | a stored SELECT      |
   |                | OUTPUT params, code | table                | (virtual table)      |
   | Use in SELECT  | No                  | Yes                  | Yes                  |
   | Parameters     | Yes                 | Yes                  | No                   |
   | Modify data    | Yes (INSERT/UPDATE) | No (side-effect free)| Only simple views    |
   | Transactions   | Yes                 | No                   | No                   |
   | TRY/CATCH      | Yes                 | No                   | No                   |
   | Plan/perf      | Cached plan         | Scalar UDFs can be   | Expanded into the    |
   |                |                     | slow; inline TVF is  | calling query        |
   |                |                     | fast (like a view    |                      |
   |                |                     | with parameters)     |                      |
   +----------------+---------------------+----------------------+----------------------+
   ===================================================================== */
USE ShopFlow;
GO

-- Stored procedure: top @Top orders by total for a year. Called from EF Core with
--   context.Database.SqlQuery<T>($"EXEC dbo.GetTopOrders {year}, {top}")  (Handbook §14.8).
CREATE OR ALTER PROCEDURE dbo.GetTopOrders
    @Year INT,
    @Top  INT
AS
BEGIN
    SET NOCOUNT ON;   -- stops "n rows affected" messages (less network chatter)

    SELECT TOP (@Top)
           o.Id, o.OrderNumber, o.CustomerId, o.Status, o.Total_Amount AS TotalAmount, o.PlacedAtUtc
    FROM dbo.Orders AS o
    WHERE o.PlacedAtUtc >= DATEFROMPARTS(@Year, 1, 1)       -- sargable year filter
      AND o.PlacedAtUtc <  DATEFROMPARTS(@Year + 1, 1, 1)
    ORDER BY o.Total_Amount DESC;
END;
GO

-- Run the procedure for the current year, top 5.
EXEC dbo.GetTopOrders @Year = 2025, @Top = 5;
GO

-- Scalar function: returns one value. Row-by-row use in a big SELECT can be slow (older versions
-- run it once per row); SQL Server 2019+ can inline simple ones.
CREATE OR ALTER FUNCTION dbo.fn_LineTotal (@UnitPrice DECIMAL(18,2), @Quantity INT)
RETURNS DECIMAL(18,2)
AS
BEGIN
    RETURN @UnitPrice * @Quantity;
END;
GO

-- Using the scalar function in a query.
SELECT TOP (10) OrderId, ProductName, dbo.fn_LineTotal(UnitPrice_Amount, Quantity) AS LineTotal
FROM dbo.OrderItems;
GO

-- Inline table-valued function: a single RETURN SELECT. The optimizer expands it like a view, so it is fast.
CREATE OR ALTER FUNCTION dbo.fn_OrdersByCustomer (@CustomerId UNIQUEIDENTIFIER)
RETURNS TABLE
AS
RETURN
(
    SELECT o.Id, o.OrderNumber, o.Status, o.Total_Amount, o.PlacedAtUtc
    FROM dbo.Orders AS o
    WHERE o.CustomerId = @CustomerId
);
GO

-- Use the TVF with CROSS APPLY to get each user's orders (like a join that takes a parameter per row).
SELECT u.FullName, f.OrderNumber, f.Total_Amount
FROM dbo.Users AS u
CROSS APPLY dbo.fn_OrdersByCustomer(u.Id) AS f;
GO

-- View: a saved SELECT. Gives reports one stable name to query.
CREATE OR ALTER VIEW dbo.vw_OrderSummary
AS
SELECT o.Id AS OrderId, o.OrderNumber, o.Status, o.Region, o.PlacedAtUtc,
       u.FullName AS CustomerName, u.Email AS CustomerEmail,
       o.Total_Amount AS TotalAmount, o.Total_Currency AS Currency,
       COUNT(oi.Id) AS LineCount, ISNULL(SUM(oi.Quantity), 0) AS ItemCount
FROM dbo.Orders AS o
JOIN dbo.Users AS u ON u.Id = o.CustomerId
LEFT JOIN dbo.OrderItems AS oi ON oi.OrderId = o.Id
GROUP BY o.Id, o.OrderNumber, o.Status, o.Region, o.PlacedAtUtc, u.FullName, u.Email, o.Total_Amount, o.Total_Currency;
GO

-- Query the view like a table; filters are pushed into the underlying query.
SELECT TOP (20) * FROM dbo.vw_OrderSummary WHERE Status = N'Paid' ORDER BY TotalAmount DESC;
GO
