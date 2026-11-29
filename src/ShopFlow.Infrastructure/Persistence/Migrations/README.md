# EF Core migrations

This folder is where the generated migration classes live. They are **not** hand-written: EF Core compares the
model (`AppDbContext` + `Persistence/Configurations`) with the last snapshot and generates the code.

The first migration, **`InitialCreate`**, is already included (generated with the command below).
Open `*_InitialCreate.cs` to see exactly which tables, columns, indexes and foreign keys EF Core creates:
`Up()` applies the change, `Down()` reverts it. `AppDbContextModelSnapshot.cs` is EF Core's record of the
current model; it compares against it to work out the NEXT migration.

`DatabaseInitializer.InitialiseDatabaseAsync` calls `Migrate()` because migrations exist. (If you deleted
them it would fall back to `EnsureCreated()`; never mix the two on one database – Handbook §14.2.)

## One-time tool setup

```bash
dotnet tool install --global dotnet-ef
```

(`Microsoft.EntityFrameworkCore.Design` is already referenced by `ShopFlow.Api`, the startup project.)

## How InitialCreate was created (and how to add the next one)

Run from the repository root:

```bash
dotnet ef migrations add InitialCreate -p src/ShopFlow.Infrastructure -s src/ShopFlow.Api -o Persistence/Migrations
```

- `-p` = project that contains the DbContext and receives the migration files (Infrastructure)
- `-s` = startup project, used to read configuration/connection string (Api)
- `-o` = output folder, relative to the `-p` project

## Apply it

The app does it at startup (`InitialiseDatabaseAsync`), or manually:

```bash
dotnet ef database update -p src/ShopFlow.Infrastructure -s src/ShopFlow.Api
```

## Later model changes

```bash
dotnet ef migrations add AddSomething -p src/ShopFlow.Infrastructure -s src/ShopFlow.Api -o Persistence/Migrations
dotnet ef migrations script -p src/ShopFlow.Infrastructure -s src/ShopFlow.Api --idempotent -o migrate.sql   # script for CI/CD
dotnet ef migrations remove -p src/ShopFlow.Infrastructure -s src/ShopFlow.Api                              # undo the last, unapplied one
```

Always read the generated file before committing: renamed columns can be generated as drop + add (data loss).
