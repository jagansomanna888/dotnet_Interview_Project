# ShopFlow SQL teaching scripts

T-SQL scripts for SQL Server 2022 that explain indexes, joins, interview queries, programmability,
transactions and tuning, using the tables EF Core creates for ShopFlow.

## Run

1. Start SQL Server and let the API create and seed the database:
   ```bash
   docker compose up -d sqlserver
   docker compose up -d api        # first start creates and seeds the ShopFlow database
   ```
2. Run a script (password comes from `docker-compose.yml`):
   ```bash
   # from the host, if sqlcmd is installed
   sqlcmd -S localhost,1433 -U sa -P "Your_strong_password123" -C -i sql/01_indexes.sql

   # or inside the container, no install needed
   docker compose exec sqlserver /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa \
     -P "Your_strong_password123" -i /dev/stdin < sql/01_indexes.sql
   ```
3. Or open the files in Azure Data Studio / SSMS: server `localhost,1433`, login `sa`,
   tick "Trust server certificate". Turn on "Include Actual Execution Plan" (Ctrl+M) to read plans.

Every script starts with `USE ShopFlow;` and can be re-run. Scripts that change data wrap the change in a
transaction that rolls back.

## Files and handbook sections

| File | Topic | Handbook |
|------|-------|----------|
| `01_indexes.sql` | Clustered/non-clustered, covering, composite order, filtered, sargable queries | §15.1 |
| `02_joins.sql` | All join types, anti-join with NOT EXISTS | §15.2 |
| `03_interview_queries.sql` | Nth highest, duplicates, window functions, pivot, DELETE vs TRUNCATE | §15.3 |
| `04_procedures_functions_views.sql` | `dbo.GetTopOrders`, functions, `vw_OrderSummary` | §15.4, §14.8 |
| `05_transactions_isolation.sql` | Transactions, atomic stock update, isolation levels, deadlocks | §15.5, §20.3 |
| `06_query_tuning.sql` | STATISTICS IO/TIME, Query Store, DMVs, sniffing, set-based vs cursor | §15.6 |
