# ShopFlow – an enterprise .NET 10 learning project

[![CI](https://github.com/jagansomanna888/dotnet_Interview_Project/actions/workflows/ci.yml/badge.svg)](https://github.com/jagansomanna888/dotnet_Interview_Project/actions/workflows/ci.yml)

ShopFlow is an **order-management Web API** (products, orders, payments, users) built with **.NET 10,
ASP.NET Core, EF Core 10 and SQL Server**, using **Clean Architecture** and **CQRS**.

It exists to make every concept in the *C# & .NET Interview Handbook (5–8 years)* concrete. Every file has
comments that explain what the code does and why, and that point to the handbook section it demonstrates,
for example `// Handbook §14.5 – N+1 problem`.

- **Find any handbook topic in the code:** [docs/CONCEPT-MAP.md](docs/CONCEPT-MAP.md)
- **How the system fits together:** [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

---

## What's inside

```text
ShopFlow.slnx
├── src/
│   ├── ShopFlow.Domain/            Entities, value objects, domain events, business rules (no dependencies)
│   ├── ShopFlow.Application/       Use cases (commands/queries), validators, mediator, interfaces
│   ├── ShopFlow.Infrastructure/    EF Core + SQL Server, Dapper, JWT, caching, payments, outbox worker
│   └── ShopFlow.Api/               Program.cs, middleware, controllers, minimal APIs, SignalR, Dockerfile
├── tests/
│   ├── ShopFlow.Domain.UnitTests/        92 tests – pure business rules
│   ├── ShopFlow.Application.UnitTests/   64 tests – handlers with Moq, validators, mediator pipeline
│   └── ShopFlow.Api.IntegrationTests/    26 tests – real API + real SQL Server in Docker (Testcontainers)
├── samples/ShopFlow.CSharpConcepts/ Runnable console app for handbook sections 1–10 (pure C# topics)
├── benchmarks/ShopFlow.Benchmarks/  BenchmarkDotNet: StringBuilder, HashSet, Span<T>, boxing
├── sql/                             T-SQL scripts for handbook section 15 (indexes, joins, window functions…)
├── docs/                            Architecture and the handbook concept map
├── docker-compose.yml               SQL Server + Redis + the API
└── .github/workflows/ci.yml         Build, unit tests, integration tests, Docker image
```

### Where to start reading

1. `src/ShopFlow.Domain/Orders/Order.cs` – the heart of the business rules.
2. `src/ShopFlow.Api/Program.cs` – how the app is wired and why middleware order matters.
3. `src/ShopFlow.Application/Features/Orders/PlaceOrderCommandHandler.cs` – one complete use case.
4. `src/ShopFlow.Application/Common/Messaging/Sender.cs` – how a mediator works internally.
5. `src/ShopFlow.Infrastructure/Persistence/` – EF Core configuration, interceptors, queries, migrations.
6. `samples/ShopFlow.CSharpConcepts` – run `dotnet run -- all` to see the C# fundamentals in action.

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for SQL Server, Redis and the integration tests)
- Optional: Visual Studio 2022/2026, Rider, or VS Code with the C# Dev Kit

## Run it

### Option A – everything in Docker

```bash
docker compose up --build
```

The API is then at `http://localhost:8080`. In this mode it runs in Development, so it applies the migration
and seeds demo data on start-up.

### Option B – API from your IDE, database in Docker

```bash
docker compose up -d sqlserver redis     # start only the database and cache
dotnet run --project src/ShopFlow.Api    # http://localhost:5080
```

Open **http://localhost:5080/swagger** to explore and call the API.
`src/ShopFlow.Api/ShopFlow.Api.http` has ready-made requests for VS / VS Code.

### Demo accounts (seeded in Development)

| Email | Password | Role | Region |
| --- | --- | --- | --- |
| admin@shopflow.local | Admin@12345 | Admin | South |
| manager.south@shopflow.local | Manager@12345 | Manager | South |
| manager.north@shopflow.local | Manager@12345 | Manager | North |
| customer@shopflow.local | Customer@12345 | Customer | South |

Discount codes: `FESTIVE10` (10%), `WELCOME5` (5%), `FLAT100` (₹100 off orders of ₹1,000 or more).
Payment providers: `fakepay` (always succeeds) and `simcard` (simulated card network).

### Try the main flow

1. `POST /api/v1/auth/login` as the customer → copy `accessToken`.
2. `GET /api/v1/products` → pick product ids.
3. `POST /api/v1/orders` with items, an address and `"discountCode": "FESTIVE10"`.
4. `POST /api/v1/orders/{id}/pay` with `{ "provider": "fakepay" }`. Call it twice: you get the same receipt (idempotency).
5. Log in as `manager.north` and try `POST /api/v1/orders/{id}/ship` → **403** (wrong region).
   As `manager.south` → success.
6. As a manager: `GET /api/v1/reports/sales-by-region?year=2026`.

## API overview

| Area | Endpoints |
| --- | --- |
| Auth | `POST /api/v1/auth/register`, `login`, `refresh`, `logout` · `GET /api/v1/auth/me` |
| Products (v1) | `GET /api/v1/products` (filter, sort, page) · `GET /{id}` · `GET /{id}/price?currency=USD` · `POST` · `PUT /{id}/price` · `POST /{id}/stock` · `DELETE /{id}` |
| Products (v2) | `GET /api/v2/products/{id}` – adds `inStock` and `displayPrice` (API versioning demo) |
| Orders | `POST /api/v1/orders` · `GET /{id}` · `GET` (search, offset paging) · `GET /feed?cursor=` (keyset paging) · `POST /{id}/pay` · `POST /{id}/ship` · `POST /{id}/cancel` |
| Reports (minimal API) | `GET /api/v1/reports/sales-by-region` · `top-customers` · `monthly-revenue` |
| Health | `GET /health/live` · `GET /health/ready` |
| Real time | SignalR hub `/hubs/orders` (event `OrderStatusChanged`) |

Errors always come back as **ProblemDetails** (`application/problem+json`) with the right status code:
400 validation, 401, 403, 404, 409 concurrency/duplicate, 422 business rule, 429 rate limit, 500.

## Run the tests

```bash
dotnet test ShopFlow.slnx                                   # everything (Docker must be running)
dotnet test tests/ShopFlow.Domain.UnitTests                 # fast, no Docker
dotnet test tests/ShopFlow.Application.UnitTests            # fast, no Docker
dotnet test tests/ShopFlow.Api.IntegrationTests             # starts SQL Server in Docker (~30 s)
```

## Other things to run

```bash
dotnet run --project samples/ShopFlow.CSharpConcepts -- all     # all C# topics; or "-- 6" for async only
dotnet run -c Release --project benchmarks/ShopFlow.Benchmarks   # BenchmarkDotNet menu (Release only!)
```

The SQL scripts in `sql/` run against the `ShopFlow` database once the API has created and seeded it.
See [sql/README.md](sql/README.md).

## Database migrations

The `InitialCreate` migration is included in `src/ShopFlow.Infrastructure/Persistence/Migrations`.
To add a new one after changing an entity:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add <Name> -p src/ShopFlow.Infrastructure -s src/ShopFlow.Api -o Persistence/Migrations
```

## Configuration

| Key | Purpose |
| --- | --- |
| `ConnectionStrings:Database` | SQL Server connection string |
| `ConnectionStrings:Redis` | Optional. When set, HybridCache uses Redis as a shared second-level cache |
| `Jwt:*` | Issuer, audience, signing key (32+ characters), token lifetimes |
| `Outbox:*` | Enable/disable the outbox worker, polling interval, batch size |
| `Cors:AllowedOrigins` | Frontend origins allowed to call the API (e.g. a React dev server) |

The `Jwt:SigningKey` in `appsettings.json` is a **development placeholder**. For anything real, override it with
`dotnet user-secrets` locally and Azure Key Vault in production (Handbook §13.6). Environment variables
override JSON with double underscores, e.g. `ConnectionStrings__Database` (Handbook §11.4).

## Tech stack

.NET 10 · C# 14 · ASP.NET Core 10 · EF Core 10 (SQL Server) · Dapper · FluentValidation · JWT bearer auth ·
HybridCache + Redis · Microsoft.Extensions.Http.Resilience (Polly) · SignalR · Asp.Versioning ·
OpenAPI + Swagger UI · xUnit · Moq · Testcontainers · BenchmarkDotNet · Docker · GitHub Actions
