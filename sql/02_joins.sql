/* =====================================================================
   02_joins.sql
   Purpose  : All join types on ShopFlow tables, plus anti-joins.
   Handbook : §15.2
   Run      : against the ShopFlow database after the API has created and
              seeded it.
   ===================================================================== */
USE ShopFlow;
GO

-- INNER JOIN: only orders that have a matching user. Rows without a match on either side disappear.
SELECT o.OrderNumber, u.FullName, o.Total_Amount
FROM dbo.Orders AS o
INNER JOIN dbo.Users AS u ON u.Id = o.CustomerId;
GO

-- LEFT JOIN: every user, with order columns NULL for users who never ordered.
SELECT u.FullName, o.OrderNumber, o.Total_Amount
FROM dbo.Users AS u
LEFT JOIN dbo.Orders AS o ON o.CustomerId = u.Id;
GO

-- RIGHT JOIN: same as the LEFT JOIN above with the tables swapped (all users kept). Most people just use LEFT.
SELECT u.FullName, o.OrderNumber
FROM dbo.Orders AS o
RIGHT JOIN dbo.Users AS u ON o.CustomerId = u.Id;
GO

-- FULL OUTER JOIN: all rows from both sides; NULLs where no match. Useful for reconciliation.
-- Here: products vs the products that appear in order lines.
SELECT p.Name AS ProductName, oi.OrderId
FROM dbo.Products AS p
FULL OUTER JOIN dbo.OrderItems AS oi ON oi.ProductId = p.Id;
GO

-- CROSS JOIN: every combination (Cartesian product), no ON clause. Here: each region x each order status.
SELECT r.Region, s.Status
FROM (VALUES (N'North'), (N'South'), (N'East'), (N'West')) AS r(Region)
CROSS JOIN (VALUES (N'Pending'), (N'Paid'), (N'Shipped'), (N'Delivered'), (N'Cancelled')) AS s(Status)
ORDER BY r.Region, s.Status;
GO

-- SELF JOIN: join a table to itself with two aliases. Here: pairs of different users in the same region.
SELECT a.FullName AS UserA, b.FullName AS UserB, a.Region
FROM dbo.Users AS a
INNER JOIN dbo.Users AS b ON a.Region = b.Region AND a.Id < b.Id;  -- a.Id < b.Id avoids (A,B) and (B,A) duplicates
GO

-- Multi-table join: order lines with order, customer and product (typical report query).
SELECT o.OrderNumber, u.FullName, oi.ProductName, oi.Quantity, oi.UnitPrice_Amount * oi.Quantity AS LineTotal
FROM dbo.Orders AS o
JOIN dbo.Users AS u ON u.Id = o.CustomerId
JOIN dbo.OrderItems AS oi ON oi.OrderId = o.Id
JOIN dbo.Products AS p ON p.Id = oi.ProductId;
GO

-- Customers with NO orders, way 1: LEFT JOIN ... WHERE right side IS NULL.
SELECT u.Id, u.FullName
FROM dbo.Users AS u
LEFT JOIN dbo.Orders AS o ON o.CustomerId = u.Id
WHERE o.Id IS NULL;
GO

-- Customers with NO orders, way 2: NOT EXISTS anti-join (preferred: clear intent, NULL-safe, stops at first match).
SELECT u.Id, u.FullName
FROM dbo.Users AS u
WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders AS o WHERE o.CustomerId = u.Id);
GO

-- Why not NOT IN? If the subquery returns even one NULL, NOT IN returns no rows at all. Avoid it for nullable columns.
SELECT u.Id, u.FullName
FROM dbo.Users AS u
WHERE u.Id NOT IN (SELECT o.CustomerId FROM dbo.Orders AS o WHERE o.CustomerId IS NOT NULL);
GO

-- Semi-join: users who HAVE at least one order, using EXISTS (no duplicate user rows, unlike a JOIN).
SELECT u.Id, u.FullName
FROM dbo.Users AS u
WHERE EXISTS (SELECT 1 FROM dbo.Orders AS o WHERE o.CustomerId = u.Id);
GO

-- Products never ordered (anti-join on OrderItems).
SELECT p.Id, p.Name
FROM dbo.Products AS p
WHERE NOT EXISTS (SELECT 1 FROM dbo.OrderItems AS oi WHERE oi.ProductId = p.Id);
GO
