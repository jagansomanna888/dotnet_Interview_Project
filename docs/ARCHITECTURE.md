# ShopFlow architecture

ShopFlow is an order-management Web API built with **Clean Architecture** (Handbook §18.1).
This document explains how the pieces fit together, how one request flows through the system, and
how the design answers the handbook's architecture and scenario questions.

## 1. Layers and dependency direction

```text
             ┌──────────────────────────────┐
             │        ShopFlow.Api          │  controllers, minimal APIs, middleware, filters,
             │   (presentation + wiring)    │  auth policies, SignalR hub, Program.cs
             └──────┬───────────────┬───────┘
                    │ uses          │ wires up (DI only)
                    ▼               ▼
┌──────────────────────────┐   ┌──────────────────────────────┐
│   ShopFlow.Application   │◀──│   ShopFlow.Infrastructure    │  EF Core + SQL Server, Dapper,
│  use cases (CQRS),       │   │  implements the interfaces   │  JWT, HybridCache/Redis, HttpClient,
│  DTOs, validators,       │   │  declared by Application     │  payments, outbox worker
│  INTERFACES (ports)      │   └──────────────────────────────┘
└────────────┬─────────────┘
             ▼
┌──────────────────────────┐
│     ShopFlow.Domain      │  entities, value objects, domain events, business rules.
│  (references nothing)    │  No EF Core, no ASP.NET, no NuGet packages.
└──────────────────────────┘
```

| Project | Holds | Depends on |
| --- | --- | --- |
| `ShopFlow.Domain` | `Order`, `Product`, `User`, `Money`, `Address`, `Email`, domain events, `Result`/`Error`, discount strategies | nothing |
| `ShopFlow.Application` | commands/queries + handlers, FluentValidation validators, pipeline behaviours, the hand-written mediator (`ISender`), interfaces such as `IOrderRepository`, `ICacheService`, `IPaymentGateway` | Domain |
| `ShopFlow.Infrastructure` | `AppDbContext`, entity configurations, interceptors, repositories, read queries, Dapper reports, JWT, password hashing, caching, payment gateways, exchange-rate client, outbox processor | Application, Domain |
| `ShopFlow.Api` | `Program.cs`, controllers (v1, v2), minimal-API reports, middleware, global exception handler, authorization policies, SignalR hub | Application (+ Infrastructure only in `Program.cs` for DI) |

**Why this matters (Dependency Inversion, §3.1 "D").** `IOrderRepository` is declared in Application and
implemented in Infrastructure. Business code never sees EF Core, so it can be unit-tested with mocks, and the
database technology can change without touching a single handler.

## 2. The life of a request: `POST /api/v1/orders`

1. **Kestrel** receives the HTTP request.
2. **Middleware pipeline** (`Program.cs`, order matters – §11.2):
   `CorrelationIdMiddleware` → `UseExceptionHandler` → `RequestTimingMiddleware` → routing → CORS →
   **authentication** (JWT read into `HttpContext.User`) → **rate limiter** → **authorization**
   (`[Authorize(Policy = CustomerOnly)]`) → output cache.
3. **Model binding** turns the JSON body into `PlaceOrderRequest`, and the controller creates `PlaceOrderCommand`.
4. `ISender.SendAsync(command)` runs the **pipeline behaviours** (Chain of Responsibility, §3.7, §18.3):
   `LoggingBehavior` → `ValidationBehavior` (FluentValidation; failure → 400) → `PerformanceBehavior` → handler.
5. **`PlaceOrderCommandHandler`** – inside `IUnitOfWork.ExecuteInTransactionAsync` (§14.6):
   loads all products in **one** query (no N+1, §14.5) → `product.RemoveStock()` → `order.AddItem()` →
   `order.ApplyDiscount(strategy)` → `order.Place()` (raises `OrderPlacedDomainEvent`) → `SaveChangesAsync`.
6. **EF Core interceptors** run during `SaveChanges` (§14.9): audit fields are filled, soft deletes become
   updates, and domain events are written to the **`OutboxMessages`** table in the *same* transaction (§18.6).
7. The handler returns `Result<PlaceOrderResponse>`; `ResultExtensions` maps it to `201 Created`
   (or to ProblemDetails with the right status code on failure, §12.8).
8. A few seconds later the **`OutboxProcessor`** background service (§6.11) reads the outbox, dispatches the
   event to `OrderPlacedSendEmailHandler`, and marks the message processed.

## 3. Key design decisions

| Decision | Why | Handbook |
| --- | --- | --- |
| Rich domain model (rules inside `Order`, `Product`) | You cannot create an invalid order; rules are tested without a database | §2.2, §18.1 |
| Hand-written mediator instead of MediatR | Shows how a mediator works; MediatR became commercial in 2025 | §18.3 |
| Result pattern for expected failures, exceptions for bugs | Failures are visible in method signatures and cheap | §8.5 |
| Repository + Unit of Work for writes, projections/Dapper for reads | CQRS: writes need rules and tracking, reads need speed | §3.5, §14.3, §14.8 |
| Optimistic concurrency with `rowversion` | Two admins editing one product → second gets 409, nothing is overwritten | §14.7 |
| Outbox pattern for domain events | "Saved but message lost" cannot happen | §18.6 |
| `TimeProvider` instead of `DateTime.Now` | Tests control time with `FakeTimeProvider` | §17.2 |
| Keyed services for payment gateways | Strategy pattern picked at runtime by name | §3.4, §11.3 |
| `HybridCache` (memory + optional Redis) | Fast, shared between instances, stampede protection | §16.1 |
| Typed `HttpClient` + standard resilience handler | No socket exhaustion; retries, circuit breaker, timeouts | §7.5, §16.2 |
| API versioning in the URL (`/api/v1`, `/api/v2`) | Old clients keep working when responses change | §12.9 |
| Integration tests against real SQL Server (Testcontainers) | EF InMemory behaves differently from SQL Server | §17.3 |

## 4. Security model

- **Authentication:** JWT access token (15 min) + rotating refresh token (7 days, stored in DB, revocable on logout) (§13.2).
- **Authorization:** role policies (`AdminOnly`, `ManagerOrAdmin`, `CustomerOnly`) plus a **resource-based**
  `SameRegion` policy: a manager may only ship orders from their own region (§13.3).
- **Ownership checks** in handlers: customers only see and pay for their own orders (§13.5 broken access control).
- **Passwords** hashed with PBKDF2 (ASP.NET Core Identity's `PasswordHasher`) (§13.6).
- **Login** returns the same error for unknown email and wrong password (no user enumeration).
- **Rate limiting:** 100 req/min per user for the API, 10 req/min for auth endpoints (§12.11).
- **Errors** never leak stack traces: 500 responses contain only a generic message and a trace id (§12.8).

## 5. Monolith or microservices?

ShopFlow is a **modular monolith** (§18.4): one deployable unit, but with clear boundaries (Domain aggregates,
feature folders, interfaces between layers). That is the right default for one team. If ordering and
catalogue later needed independent scaling or release cycles, the outbox events are already the seam where a
service could be split out.

## 6. Communication

- **Synchronous:** REST over HTTP for the frontend; a typed `HttpClient` with retries/circuit breaker for the
  external exchange-rate API (§18.5, §20.7).
- **Asynchronous:** domain events through the outbox. Today the outbox processor dispatches them in-process;
  in a distributed setup the same processor would publish them to a message broker.
- **Real time:** SignalR hub at `/hubs/orders` pushes order status changes to the customer and to staff.

## 7. Deploying to Azure

A typical production setup (§19.1–§19.6):

| Concern | Azure service |
| --- | --- |
| Host the API container | Azure Container Apps or App Service (deployment slots for zero-downtime swaps) |
| Database | Azure SQL Database (apply the EF migration in the pipeline, not at app start-up) |
| Cache | Azure Cache for Redis → set `ConnectionStrings:Redis` and HybridCache uses it as L2 |
| Secrets | Azure Key Vault + Managed Identity (no passwords in config) |
| Messaging | Azure Service Bus topic `order-events`: the outbox processor publishes there, billing/shipping subscribe |
| Background jobs | the outbox worker can stay in the API, or move to an Azure Function with a timer trigger |
| Monitoring | Application Insights via OpenTelemetry; correlation id is already on every log line |
| CI/CD | the included GitHub Actions workflow builds, tests and builds the Docker image on every push |

## 8. Interview scenarios in this codebase

| Handbook scenario | Where ShopFlow handles it |
| --- | --- |
| §20.1 Slow API | `PerformanceBehavior` logs slow handlers; `RequestTimingMiddleware`; `AsNoTracking` projections; compiled query in `OrderQueries`; indexes in the migration and `sql/01_indexes.sql` |
| §20.2 Memory growth | `IHttpClientFactory` (no `new HttpClient()`), cache entries always have expiry, scoped DbContext via `IServiceScopeFactory` in the background worker |
| §20.3 Last item race | Stock removal and order insert in one transaction; `rowversion` concurrency on `Product`; atomic SQL pattern in `sql/05_transactions_isolation.sql` |
| §20.4 Payment succeeded but save failed | `Order.MarkAsPaid` is idempotent; payment request carries an idempotency key; paying twice returns the same receipt |
| §20.5 Large uploads | Not implemented; the recommended design (SAS URL → Blob Storage → event) applies unchanged |
| §20.6 Multi-tenant security | Same technique as the `SameRegion` policy + EF global query filter (used here for soft delete) |
| §20.7 Unreliable third party | `ExchangeRateClient` with `AddStandardResilienceHandler`, cached rates, graceful `null` fallback |
| §20.8 Bulk emails | Emails are sent by the outbox worker in batches, never inside the HTTP request |
| §20.9 PR reviews | `.editorconfig`, analyzers, Central Package Management, CI on every push |
| §20.10 Decisions and trade-offs | Section 3 of this document |
