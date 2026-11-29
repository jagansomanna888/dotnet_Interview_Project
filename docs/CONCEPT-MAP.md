# Handbook → code concept map

Every concept from the *C# & .NET Interview Handbook* and where to see it in this repository.
Search the code for `Handbook §X.Y` to jump to the exact comment. Files are listed with the most references first.

Scenario questions (§20) are answered with links to the code in [ARCHITECTURE.md](ARCHITECTURE.md#interview-scenarios-in-this-codebase).


## 1. C# fundamentals

| § | Concept | Where to look |
| --- | --- | --- |
| 1.1 | value vs reference types | `src/ShopFlow.Domain/ValueObjects/Money.cs`<br>`tests/ShopFlow.Domain.UnitTests/MoneyTests.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |
| 1.2 | stack vs heap | `samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs`<br>`src/ShopFlow.Application/Features/Products/ProductCache.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/07_Memory.cs` |
| 1.3 | boxing/unboxing | `benchmarks/ShopFlow.Benchmarks/BoxingBenchmarks.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |
| 1.4 | string immutability & StringBuilder | `tests/ShopFlow.Domain.UnitTests/MoneyTests.cs`<br>`benchmarks/ShopFlow.Benchmarks/StringBuildingBenchmarks.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |
| 1.5 | const vs readonly vs static readonly | `src/ShopFlow.Application/Behaviors/PerformanceBehavior.cs`<br>`src/ShopFlow.Domain/Users/User.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |
| 1.6 | nullable value types & ?. ?? ??= | `src/ShopFlow.Application/Features/Products/GetProductPriceInCurrencyQueryHandler.cs`<br>`src/ShopFlow.Domain/Users/User.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |
| 1.7 | var vs dynamic vs object | `samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |
| 1.8 | ref/out/in | `samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |
| 1.9 | equality (== Equals ReferenceEquals, GetHashCode) | `src/ShopFlow.Domain/Common/Entity.cs`<br>`tests/ShopFlow.Domain.UnitTests/EntityEqualityTests.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/01_Fundamentals.cs` |

## 2. OOP

| § | Concept | Where to look |
| --- | --- | --- |
| 2.1 | class vs struct vs record (record struct, with) | `tests/ShopFlow.Domain.UnitTests/MoneyTests.cs`<br>`src/ShopFlow.Application/Features/Dtos.cs`<br>`src/ShopFlow.Infrastructure/ExternalApis/ExchangeRateClient.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Configurations/ComplexTypeMappingExtensions.cs` |
| 2.2 | four pillars (encapsulation, abstraction, inheritance, polymorphism) | `src/ShopFlow.Infrastructure/Persistence/Configurations/OrderConfiguration.cs`<br>`src/ShopFlow.Domain/Orders/Order.cs`<br>`src/ShopFlow.Domain/Orders/Discounts/DiscountPolicy.cs`<br>`src/ShopFlow.Domain/Common/AggregateRoot.cs` |
| 2.3 | abstract class vs interface (default interface methods) | `src/ShopFlow.Domain/Common/Entity.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/02_Oop.cs` |
| 2.4 | overloading vs overriding | `src/ShopFlow.Domain/Orders/Discounts/DiscountPolicy.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/02_Oop.cs` |
| 2.5 | virtual/override/new/sealed | `samples/ShopFlow.CSharpConcepts/Topics/02_Oop.cs` |
| 2.6 | static classes/members, static ctor | `src/ShopFlow.Application/Features/Auth/AuthResponseFactory.cs`<br>`src/ShopFlow.Infrastructure/Persistence/DatabaseInitializer.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/02_Oop.cs` |
| 2.7 | access modifiers | `src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Application/Features/Auth/RegisterUserCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/ExternalApis/ExchangeRateClient.cs`<br>`src/ShopFlow.Domain/Orders/OrderItem.cs` |
| 2.8 | composition over inheritance | `samples/ShopFlow.CSharpConcepts/Topics/02_Oop.cs` |

## 3. SOLID & patterns

| § | Concept | Where to look |
| --- | --- | --- |
| 3.1 | SOLID | `src/ShopFlow.Application/Abstractions/Services/Services.cs`<br>`src/ShopFlow.Application/ShopFlow.Application.csproj`<br>`src/ShopFlow.Application/Discounts/DiscountPolicyFactory.cs`<br>`src/ShopFlow.Application/Abstractions/Persistence/Repositories.cs` |
| 3.2 | Singleton (Lazy<T>, AddSingleton) | `src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Application/Discounts/DiscountPolicyFactory.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/03_SolidAndPatterns.cs` |
| 3.3 | Factory | `src/ShopFlow.Application/Discounts/DiscountPolicyFactory.cs`<br>`src/ShopFlow.Application/Abstractions/Services/Services.cs`<br>`src/ShopFlow.Application/Features/Orders/PayOrderCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/Payments/PaymentGatewayFactory.cs` |
| 3.4 | Strategy (+ keyed services) | `src/ShopFlow.Application/Abstractions/Services/Services.cs`<br>`src/ShopFlow.Infrastructure/Payments/PaymentGatewayFactory.cs`<br>`src/ShopFlow.Application/Discounts/DiscountPolicyFactory.cs`<br>`src/ShopFlow.Application/Features/Orders/OrderRequests.cs` |
| 3.5 | Repository & Unit of Work | `src/ShopFlow.Application/Abstractions/Persistence/Repositories.cs`<br>`src/ShopFlow.Application/Features/Auth/AuthResponseFactory.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Repositories/OrderRepository.cs` |
| 3.6 | Decorator | `src/ShopFlow.Application/Behaviors/LoggingBehavior.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/03_SolidAndPatterns.cs` |
| 3.7 | Observer, Adapter, Builder, Mediator, Chain of Responsibility, Options | `samples/ShopFlow.CSharpConcepts/Topics/03_SolidAndPatterns.cs`<br>`src/ShopFlow.Application/Common/Messaging/Sender.cs`<br>`src/ShopFlow.Application/Abstractions/Messaging/Messaging.cs`<br>`src/ShopFlow.Application/Behaviors/LoggingBehavior.cs` |

## 4. Collections & generics

| § | Concept | Where to look |
| --- | --- | --- |
| 4.1 | choosing a collection (List, Dictionary, HashSet, Queue, Stack, ConcurrentDictionary, Frozen/Immutable) | `benchmarks/ShopFlow.Benchmarks/LookupBenchmarks.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/04_CollectionsAndGenerics.cs`<br>`src/ShopFlow.Application/Discounts/DiscountPolicyFactory.cs`<br>`src/ShopFlow.Application/Common/Messaging/Sender.cs` |
| 4.2 | IEnumerable vs ICollection vs IList vs IQueryable | `src/ShopFlow.Infrastructure/Persistence/Queries/ProductQueries.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/OrderQueries.cs`<br>`src/ShopFlow.Domain/Orders/Order.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/04_CollectionsAndGenerics.cs` |
| 4.3 | generics & constraints | `src/ShopFlow.Application/Common/Messaging/Sender.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/04_CollectionsAndGenerics.cs`<br>`src/ShopFlow.Application/EventHandlers/OrderStatusNotificationHandler.cs`<br>`src/ShopFlow.Application/Common/Models.cs` |
| 4.4 | covariance/contravariance | `src/ShopFlow.Application/Abstractions/Messaging/Messaging.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/04_CollectionsAndGenerics.cs` |
| 4.5 | yield return, IAsyncEnumerable | `samples/ShopFlow.CSharpConcepts/Topics/04_CollectionsAndGenerics.cs` |

## 5. Delegates/LINQ

| § | Concept | Where to look |
| --- | --- | --- |
| 5.1 | delegates, Func, Action, Predicate, multicast | `src/ShopFlow.Application/Abstractions/Messaging/Messaging.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/ProductQueries.cs`<br>`src/ShopFlow.Api/ErrorHandling/ResultExtensions.cs`<br>`samples/ShopFlow.CSharpConcepts/Program.cs` |
| 5.2 | events (EventHandler<T>, leaks) | `samples/ShopFlow.CSharpConcepts/Topics/07_Memory.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/05_DelegatesAndLinq.cs` |
| 5.3 | lambdas & closures | `src/ShopFlow.Application/Common/Messaging/Sender.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/05_DelegatesAndLinq.cs` |
| 5.4 | extension methods | `samples/ShopFlow.CSharpConcepts/Topics/05_DelegatesAndLinq.cs`<br>`src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Application/Features/Orders/CurrentUserExtensions.cs`<br>`src/ShopFlow.Infrastructure/Persistence/DatabaseInitializer.cs` |
| 5.5 | LINQ operators | `src/ShopFlow.Domain/Orders/Order.cs`<br>`src/ShopFlow.Infrastructure/Persistence/DatabaseInitializer.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Interceptors/DomainEventsToOutboxInterceptor.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/05_DelegatesAndLinq.cs` |
| 5.6 | deferred vs immediate execution, Any vs Count, First/Single | `samples/ShopFlow.CSharpConcepts/Topics/05_DelegatesAndLinq.cs`<br>`src/ShopFlow.Application/Behaviors/ValidationBehavior.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/ProductQueries.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Repositories/ProductRepository.cs` |

## 6. Async

| § | Concept | Where to look |
| --- | --- | --- |
| 6.1 | async/await, state machine | `src/ShopFlow.Application/Common/Messaging/DomainEventDispatcher.cs`<br>`src/ShopFlow.Infrastructure/Payments/SimulatedCardGateway.cs`<br>`src/ShopFlow.Infrastructure/Outbox/OutboxProcessor.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.2 | Task vs Thread | `samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.3 | CPU-bound vs I/O-bound, Task.Run | `src/ShopFlow.Infrastructure/Payments/SimulatedCardGateway.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.4 | Task.WhenAll/WhenAny, Parallel.ForEachAsync | `samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs`<br>`src/ShopFlow.Application/Behaviors/ValidationBehavior.cs`<br>`src/ShopFlow.Application/Common/Messaging/DomainEventDispatcher.cs`<br>`samples/ShopFlow.CSharpConcepts/README.md` |
| 6.5 | deadlocks, .Result/.Wait | `samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.6 | ConfigureAwait(false) | `samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.7 | async void | `samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.8 | CancellationToken | `src/ShopFlow.Infrastructure/Payments/SimulatedCardGateway.cs`<br>`src/ShopFlow.Infrastructure/Outbox/OutboxProcessor.cs`<br>`src/ShopFlow.Api/ErrorHandling/GlobalExceptionHandler.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.9 | Task vs ValueTask | `samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.10 | thread safety: lock, Interlocked, SemaphoreSlim, concurrent collections | `src/ShopFlow.Application/Common/Messaging/Sender.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/04_CollectionsAndGenerics.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |
| 6.11 | BackgroundService/IHostedService + IServiceScopeFactory | `src/ShopFlow.Infrastructure/Outbox/OutboxProcessor.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/Persistence/DatabaseInitializer.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/06_AsyncAndThreading.cs` |

## 7. Memory

| § | Concept | Where to look |
| --- | --- | --- |
| 7.1 | GC | `samples/ShopFlow.CSharpConcepts/Topics/07_Memory.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs` |
| 7.2 | generations, LOH, ArrayPool | `samples/ShopFlow.CSharpConcepts/Topics/07_Memory.cs` |
| 7.3 | IDisposable/using/await using | `src/ShopFlow.Infrastructure/Persistence/SqlConnectionFactory.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/07_Memory.cs`<br>`src/ShopFlow.Infrastructure/Persistence/IDbConnectionFactory.cs` |
| 7.4 | dispose pattern & finalizers | `samples/ShopFlow.CSharpConcepts/Topics/07_Memory.cs` |
| 7.5 | memory leaks (events, statics, caches, HttpClient per request → IHttpClientFactory, captive deps) | `src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/Payments/PaymentGatewayFactory.cs`<br>`src/ShopFlow.Infrastructure/ExternalApis/ExchangeRateClient.cs` |
| 7.6 | Span<T>/Memory<T> | `samples/ShopFlow.CSharpConcepts/Topics/07_Memory.cs`<br>`src/ShopFlow.Application/Features/Products/ProductCache.cs`<br>`src/ShopFlow.Domain/Orders/Order.cs`<br>`benchmarks/ShopFlow.Benchmarks/ParsingBenchmarks.cs` |

## 8. Exceptions

| § | Concept | Where to look |
| --- | --- | --- |
| 8.1 | try/catch/finally | `src/ShopFlow.Application/Behaviors/PerformanceBehavior.cs`<br>`src/ShopFlow.Api/Middleware/RequestTimingMiddleware.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/08_Exceptions.cs` |
| 8.2 | throw vs throw ex, InnerException | `samples/ShopFlow.CSharpConcepts/Topics/08_Exceptions.cs`<br>`src/ShopFlow.Application/Behaviors/LoggingBehavior.cs`<br>`src/ShopFlow.Infrastructure/Persistence/SqlConnectionFactory.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Repositories/UnitOfWork.cs` |
| 8.3 | custom exceptions | `src/ShopFlow.Domain/Exceptions/DomainExceptions.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/08_Exceptions.cs` |
| 8.4 | exception filters (when) | `src/ShopFlow.Infrastructure/Outbox/OutboxProcessor.cs`<br>`src/ShopFlow.Infrastructure/ExternalApis/ExchangeRateClient.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/08_Exceptions.cs` |
| 8.5 | best practices + Result pattern | `samples/ShopFlow.CSharpConcepts/Topics/08_Exceptions.cs`<br>`src/ShopFlow.Application/Behaviors/LoggingBehavior.cs`<br>`src/ShopFlow.Application/Features/Auth/RegisterUserCommandHandler.cs`<br>`src/ShopFlow.Application/Features/Orders/PayOrderCommandHandler.cs` |

## 9. Modern C#

| § | Concept | Where to look |
| --- | --- | --- |
| 9.1 | nullable reference types | `Directory.Build.props`<br>`src/ShopFlow.Infrastructure/Persistence/AppDbContext.cs`<br>`src/ShopFlow.Api/Services/CurrentUser.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/09_ModernCSharp.cs` |
| 9.2 | pattern matching & switch expressions, list patterns | `src/ShopFlow.Domain/Orders/Order.cs`<br>`src/ShopFlow.Application/Features/Orders/PlaceOrderCommandValidator.cs`<br>`src/ShopFlow.Application/Features/Orders/OrderFeedCursor.cs`<br>`src/ShopFlow.Application/Features/Products/AdjustStockCommandHandler.cs` |
| 9.3 | records, init, with | `src/ShopFlow.Application/Features/Dtos.cs`<br>`src/ShopFlow.Application/Features/Auth/AuthRequests.cs`<br>`src/ShopFlow.Application/Features/Orders/SearchOrdersQueryHandler.cs`<br>`src/ShopFlow.Domain/ValueObjects/Address.cs` |
| 9.4 | required members | `src/ShopFlow.Application/Abstractions/Services/Services.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/09_ModernCSharp.cs` |
| 9.5 | primary constructors | `src/ShopFlow.Application/Features/Auth/RegisterUserCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/Persistence/AppDbContext.cs`<br>`src/ShopFlow.Domain/Exceptions/DomainExceptions.cs`<br>`src/ShopFlow.Api/Middleware/RequestTimingMiddleware.cs` |
| 9.6 | collection expressions | `src/ShopFlow.Application/Features/Auth/RegisterUserCommandValidator.cs`<br>`src/ShopFlow.Infrastructure/Payments/PaymentGatewayFactory.cs`<br>`src/ShopFlow.Domain/Users/User.cs`<br>`src/ShopFlow.Domain/Common/AggregateRoot.cs` |
| 9.7 | others (raw string literals, file-scoped namespaces, global usings, field keyword, top-level statements) | `samples/ShopFlow.CSharpConcepts/Topics/09_ModernCSharp.cs`<br>`Directory.Build.props`<br>`src/ShopFlow.Application/EventHandlers/OrderPlacedSendEmailHandler.cs`<br>`src/ShopFlow.Infrastructure/Persistence/DatabaseInitializer.cs` |

## 10. .NET platform

| § | Concept | Where to look |
| --- | --- | --- |
| 10.1 | compile/IL/JIT, Native AOT, ReadyToRun | `src/ShopFlow.Application/Features/Products/CreateProductCommandValidator.cs`<br>`samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs` |
| 10.2 | CLR/CTS/CLS/BCL | `samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs` |
| 10.3 | managed vs unmanaged, P/Invoke | `samples/ShopFlow.CSharpConcepts/ShopFlow.CSharpConcepts.csproj`<br>`samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs` |
| 10.4 | .NET Framework vs .NET | `Directory.Build.props`<br>`samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs` |
| 10.5 | .NET Standard | `samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs` |
| 10.6 | assemblies, NuGet, csproj, Central Package Management | `Directory.Build.props`<br>`Directory.Packages.props`<br>`samples/ShopFlow.CSharpConcepts/ShopFlow.CSharpConcepts.csproj`<br>`samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs` |
| 10.7 | reflection & attributes | `samples/ShopFlow.CSharpConcepts/Topics/10_Platform.cs`<br>`src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Application/Common/Messaging/Sender.cs`<br>`src/ShopFlow.Application/Common/Messaging/DomainEventDispatcher.cs` |

## 11. ASP.NET Core

| § | Concept | Where to look |
| --- | --- | --- |
| 11.1 | Program.cs & hosting model | `src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Api/Program.cs`<br>`src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs` |
| 11.2 | middleware pipeline & order, Use/Run/Map, middleware vs filters | `src/ShopFlow.Infrastructure/Authentication/JwtAuthenticationExtensions.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Interceptors/AuditableEntityInterceptor.cs`<br>`src/ShopFlow.Api/Program.cs`<br>`src/ShopFlow.Api/Middleware/RequestTimingMiddleware.cs` |
| 11.3 | DI lifetimes (transient/scoped/singleton), captive dependency, keyed services, IEnumerable<T> | `src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Application/Common/Messaging/Sender.cs`<br>`src/ShopFlow.Infrastructure/Payments/PaymentGatewayFactory.cs` |
| 11.4 | configuration sources & order | `docker-compose.yml`<br>`src/ShopFlow.Infrastructure/Authentication/JwtAuthenticationExtensions.cs`<br>`src/ShopFlow.Api/Program.cs`<br>`tests/ShopFlow.Api.IntegrationTests/Infrastructure/ShopFlowApiFactory.cs` |
| 11.5 | options pattern (IOptions/Snapshot/Monitor, ValidateOnStart) | `src/ShopFlow.Application/EventHandlers/ProductStockLowHandler.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/Authentication/JwtAuthenticationExtensions.cs`<br>`src/ShopFlow.Infrastructure/Authentication/JwtOptions.cs` |
| 11.6 | environments | `src/ShopFlow.Api/Program.cs` |
| 11.7 | structured logging, scopes, levels | `src/ShopFlow.Application/Behaviors/LoggingBehavior.cs`<br>`src/ShopFlow.Api/Middleware/RequestTimingMiddleware.cs`<br>`src/ShopFlow.Api/Middleware/CorrelationIdMiddleware.cs`<br>`src/ShopFlow.Infrastructure/Notifications/LoggingEmailSender.cs` |

## 12. Web API

| § | Concept | Where to look |
| --- | --- | --- |
| 12.1 | REST, verbs, idempotency, status codes | `src/ShopFlow.Application/Features/Orders/PayOrderCommandHandler.cs`<br>`src/ShopFlow.Application/Features/Auth/LogoutCommandHandler.cs`<br>`src/ShopFlow.Application/Features/Products/CreateProductCommandHandler.cs`<br>`src/ShopFlow.Domain/Orders/Order.cs` |
| 12.2 | controllers vs minimal APIs, [ApiController] | `src/ShopFlow.Api/Program.cs`<br>`src/ShopFlow.Api/Controllers/V1/AuthController.cs`<br>`src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs`<br>`src/ShopFlow.Api/ErrorHandling/ResultExtensions.cs` |
| 12.3 | routing & constraints | `src/ShopFlow.Api/Controllers/V1/ProductsController.cs` |
| 12.4 | model binding sources | `src/ShopFlow.Api/Controllers/V1/ProductsController.cs`<br>`src/ShopFlow.Api/Endpoints/ReportEndpoints.cs` |
| 12.5 | validation (DataAnnotations, FluentValidation) | `src/ShopFlow.Application/Behaviors/ValidationBehavior.cs`<br>`src/ShopFlow.Application/Common/Exceptions/ApplicationExceptions.cs`<br>`src/ShopFlow.Application/Features/Auth/RegisterUserCommandValidator.cs`<br>`src/ShopFlow.Application/Features/Orders/PlaceOrderCommandValidator.cs` |
| 12.6 | filters | `src/ShopFlow.Api/Controllers/V1/OrdersController.cs`<br>`src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs`<br>`src/ShopFlow.Api/Filters/AuditActionFilter.cs` |
| 12.7 | return types ActionResult<T>/TypedResults | `src/ShopFlow.Api/ErrorHandling/ResultExtensions.cs`<br>`src/ShopFlow.Api/Endpoints/ReportEndpoints.cs` |
| 12.8 | global error handling, IExceptionHandler, ProblemDetails | `src/ShopFlow.Application/Behaviors/ValidationBehavior.cs`<br>`src/ShopFlow.Application/Common/Exceptions/ApplicationExceptions.cs`<br>`src/ShopFlow.Domain/Exceptions/DomainExceptions.cs`<br>`src/ShopFlow.Api/Program.cs` |
| 12.9 | API versioning | `src/ShopFlow.Api/Contracts/ApiRequests.cs`<br>`src/ShopFlow.Api/Controllers/V2/ProductsV2Controller.cs`<br>`src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs`<br>`tests/ShopFlow.Api.IntegrationTests/Tests/ProductsTests.cs` |
| 12.10 | pagination (offset vs keyset) | `src/ShopFlow.Application/Common/Models.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/OrderQueries.cs`<br>`src/ShopFlow.Api/Controllers/V1/OrdersController.cs`<br>`src/ShopFlow.Application/Features/Reports/GetTopCustomersQueryHandler.cs` |
| 12.11 | rate limiting & OpenAPI | `src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs`<br>`src/ShopFlow.Api/Program.cs` |

## 13. Security

| § | Concept | Where to look |
| --- | --- | --- |
| 13.1 | authentication vs authorization (401 vs 403) | `src/ShopFlow.Application/Features/Orders/CancelOrderCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/Authentication/JwtAuthenticationExtensions.cs`<br>`src/ShopFlow.Api/Controllers/V1/OrdersController.cs` |
| 13.2 | JWT, access vs refresh tokens, logout, token storage, OAuth/OIDC | `src/ShopFlow.Application/Features/Auth/AuthResponseFactory.cs`<br>`src/ShopFlow.Api/Controllers/V1/AuthController.cs`<br>`src/ShopFlow.Application/Abstractions/Services/Services.cs`<br>`src/ShopFlow.Application/Features/Auth/AuthRequests.cs` |
| 13.3 | role/claim/policy/resource-based authorization | `src/ShopFlow.Api/Authorization/Policies.cs`<br>`src/ShopFlow.Application/Features/Orders/PayOrderCommandHandler.cs`<br>`src/ShopFlow.Application/Features/Orders/ShipOrderCommandHandler.cs`<br>`src/ShopFlow.Application/Features/Orders/CancelOrderCommandHandler.cs` |
| 13.4 | CORS, preflight | `src/ShopFlow.Api/Program.cs`<br>`src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs` |
| 13.5 | attacks: SQL injection, XSS, CSRF, broken access control, mass assignment, data exposure | `src/ShopFlow.Application/Features/Auth/LoginCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/ProductQueries.cs`<br>`src/ShopFlow.Application/Behaviors/LoggingBehavior.cs`<br>`src/ShopFlow.Application/Features/Dtos.cs` |
| 13.6 | secrets (user-secrets, Key Vault), password hashing, Data Protection | `src/ShopFlow.Application/Abstractions/Services/Services.cs`<br>`src/ShopFlow.Application/Features/Auth/RegisterUserCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/Authentication/PasswordHasherService.cs` |

## 14. EF Core

| § | Concept | Where to look |
| --- | --- | --- |
| 14.1 | DbContext/DbSet, IEntityTypeConfiguration | `src/ShopFlow.Infrastructure/Persistence/AppDbContext.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Configurations/UserConfiguration.cs` |
| 14.2 | code-first, migrations | `src/ShopFlow.Infrastructure/Persistence/DatabaseInitializer.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Migrations/README.md` |
| 14.3 | change tracking, AsNoTracking, entity states, ExecuteUpdate/ExecuteDelete | `src/ShopFlow.Infrastructure/Persistence/Interceptors/AuditableEntityInterceptor.cs`<br>`src/ShopFlow.Application/Abstractions/Queries/ReadQueries.cs`<br>`src/ShopFlow.Infrastructure/Persistence/AppDbContext.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/ProductQueries.cs` |
| 14.4 | loading strategies (eager, explicit, lazy, projection) | `src/ShopFlow.Application/Abstractions/Queries/ReadQueries.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/ProductQueries.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Repositories/OrderRepository.cs` |
| 14.5 | N+1, cartesian explosion, AsSplitQuery | `src/ShopFlow.Infrastructure/Persistence/Queries/OrderQueries.cs`<br>`src/ShopFlow.Application/Abstractions/Persistence/Repositories.cs`<br>`src/ShopFlow.Application/Features/Orders/PlaceOrderCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Repositories/OrderRepository.cs` |
| 14.6 | transactions | `src/ShopFlow.Application/Abstractions/Persistence/Repositories.cs`<br>`src/ShopFlow.Application/Features/Auth/RefreshTokenCommandHandler.cs`<br>`src/ShopFlow.Application/Features/Orders/PlaceOrderCommandHandler.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs` |
| 14.7 | optimistic concurrency, rowversion | `src/ShopFlow.Application/Features/Products/UpdateProductPriceCommandHandler.cs`<br>`sql/05_transactions_isolation.sql`<br>`src/ShopFlow.Application/Common/Exceptions/ApplicationExceptions.cs`<br>`src/ShopFlow.Application/Abstractions/Persistence/Repositories.cs` |
| 14.8 | raw SQL, FromSql, Dapper | `sql/04_procedures_functions_views.sql`<br>`src/ShopFlow.Application/Abstractions/Queries/ReadQueries.cs`<br>`sql/README.md`<br>`src/ShopFlow.Application/Features/Reports/GetSalesByRegionQueryHandler.cs` |
| 14.9 | global query filters, interceptors, compiled queries, DbContext pooling, value conversions, owned/complex types, ToQueryString | `src/ShopFlow.Infrastructure/Persistence/Configurations/OrderConfiguration.cs`<br>`src/ShopFlow.Domain/Common/IAuditableEntity.cs`<br>`src/ShopFlow.Application/Features/Products/ProductRequests.cs`<br>`src/ShopFlow.Application/Features/Products/DeleteProductCommandHandler.cs` |

## 15. SQL Server

| § | Concept | Where to look |
| --- | --- | --- |
| 15.1 | clustered vs non-clustered, covering index, composite order | `src/ShopFlow.Infrastructure/Persistence/Queries/OrderQueries.cs`<br>`sql/01_indexes.sql`<br>`sql/README.md`<br>`src/ShopFlow.Application/Features/Products/CreateProductCommandHandler.cs` |
| 15.2 | joins | `sql/README.md`<br>`sql/02_joins.sql`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/ReportQueries.cs` |
| 15.3 | query patterns (nth highest, duplicates, window functions, running totals, WHERE vs HAVING, ROW_NUMBER/RANK/DENSE_RANK, DELETE vs TRUNCATE, UNION) | `src/ShopFlow.Infrastructure/Persistence/Queries/ReportQueries.cs`<br>`sql/README.md`<br>`sql/03_interview_queries.sql`<br>`src/ShopFlow.Application/Abstractions/Queries/ReadQueries.cs` |
| 15.4 | procs vs functions vs views | `sql/04_procedures_functions_views.sql`<br>`sql/README.md` |
| 15.5 | transactions & isolation levels | `sql/05_transactions_isolation.sql`<br>`sql/README.md` |
| 15.6 | query tuning | `sql/06_query_tuning.sql`<br>`sql/README.md`<br>`src/ShopFlow.Application/Features/Orders/GetMyOrdersFeedQueryHandler.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Queries/ReportQueries.cs` |

## 16. Performance

| § | Concept | Where to look |
| --- | --- | --- |
| 16.1 | caching (IMemoryCache, IDistributedCache/Redis, HybridCache, output caching, cache-aside, stampede) | `src/ShopFlow.Application/Features/Products/GetProductByIdQueryHandler.cs`<br>`src/ShopFlow.Infrastructure/Caching/HybridCacheService.cs`<br>`src/ShopFlow.Api/Extensions/ReportsOutputCachePolicy.cs`<br>`src/ShopFlow.Application/Abstractions/Services/Services.cs` |
| 16.2 | API performance fixes, resilience handlers (retry/circuit breaker/timeout) | `src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Application/Abstractions/Services/Services.cs`<br>`src/ShopFlow.Application/Features/Products/ProductRequests.cs`<br>`src/ShopFlow.Application/Features/Products/GetProductPriceInCurrencyQueryHandler.cs` |
| 16.3 | measuring (BenchmarkDotNet, App Insights, dotnet-counters) | `src/ShopFlow.Application/Behaviors/PerformanceBehavior.cs`<br>`src/ShopFlow.Api/Middleware/RequestTimingMiddleware.cs`<br>`benchmarks/ShopFlow.Benchmarks/ShopFlow.Benchmarks.csproj` |

## 17. Testing

| § | Concept | Where to look |
| --- | --- | --- |
| 17.1 | unit/integration/E2E | `tests/ShopFlow.Domain.UnitTests/OrderTests.cs`<br>`tests/ShopFlow.Domain.UnitTests/ShopFlow.Domain.UnitTests.csproj`<br>`tests/ShopFlow.Application.UnitTests/ShopFlow.Application.UnitTests.csproj`<br>`tests/ShopFlow.Application.UnitTests/PlaceOrderCommandHandlerTests.cs` |
| 17.2 | xUnit + Moq, Fact/Theory, AAA, TimeProvider/FakeTimeProvider | `tests/ShopFlow.Domain.UnitTests/OrderTests.cs`<br>`tests/ShopFlow.Application.UnitTests/PlaceOrderCommandHandlerTests.cs`<br>`src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Application/Behaviors/PerformanceBehavior.cs` |
| 17.3 | WebApplicationFactory integration tests | `src/ShopFlow.Api/Program.cs`<br>`tests/ShopFlow.Domain.UnitTests/OrderTests.cs`<br>`tests/ShopFlow.Application.UnitTests/PlaceOrderCommandHandlerTests.cs`<br>`tests/ShopFlow.Api.IntegrationTests/ShopFlow.Api.IntegrationTests.csproj` |
| 17.4 | habits | `tests/ShopFlow.Application.UnitTests/TestData.cs` |

## 18. Architecture

| § | Concept | Where to look |
| --- | --- | --- |
| 18.1 | clean architecture layers | `src/ShopFlow.Application/EventHandlers/ProductStockLowHandler.cs`<br>`src/ShopFlow.Application/Abstractions/Persistence/Repositories.cs`<br>`src/ShopFlow.Infrastructure/DependencyInjection.cs`<br>`src/ShopFlow.Infrastructure/ShopFlow.Infrastructure.csproj` |
| 18.2 | vertical slice | src/ShopFlow.Application/Features (one folder per feature: requests + handlers + validators side by side) |
| 18.3 | CQRS & MediatR (pipeline behaviours) | `src/ShopFlow.Application/Behaviors/LoggingBehavior.cs`<br>`tests/ShopFlow.Application.UnitTests/SenderPipelineTests.cs`<br>`src/ShopFlow.Application/DependencyInjection.cs`<br>`src/ShopFlow.Application/Behaviors/ValidationBehavior.cs` |
| 18.4 | monolith vs microservices | docs/ARCHITECTURE.md – "Monolith or microservices?" |
| 18.5 | sync/async communication, API gateway | docs/ARCHITECTURE.md – "Communication" |
| 18.6 | saga, outbox, idempotent consumers | `src/ShopFlow.Application/Common/Messaging/DomainEventDispatcher.cs`<br>`src/ShopFlow.Infrastructure/Outbox/OutboxProcessor.cs`<br>`src/ShopFlow.Infrastructure/Persistence/Outbox/OutboxMessage.cs`<br>`src/ShopFlow.Application/EventHandlers/OrderPlacedSendEmailHandler.cs` |
| 18.7 | observability, correlation ids, OpenTelemetry | `src/ShopFlow.Application/Behaviors/LoggingBehavior.cs`<br>`src/ShopFlow.Api/Middleware/CorrelationIdMiddleware.cs`<br>`src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs` |

## 19. Azure & deployment

| § | Concept | Where to look |
| --- | --- | --- |
| 19.1 | Azure services | docs/ARCHITECTURE.md – "Deploying to Azure" |
| 19.2 | Managed Identity & Key Vault | `src/ShopFlow.Infrastructure/Authentication/JwtOptions.cs` |
| 19.3 | Service Bus queue vs topic | docs/ARCHITECTURE.md – "Deploying to Azure" (outbox → Service Bus) |
| 19.4 | Azure Functions | docs/ARCHITECTURE.md – "Deploying to Azure" |
| 19.5 | Docker multi-stage, port 8080, non-root | `src/ShopFlow.Api/Dockerfile`<br>`docker-compose.yml`<br>`src/ShopFlow.Api/ShopFlow.Api.csproj` |
| 19.6 | CI/CD, zero-downtime, health checks | `src/ShopFlow.Infrastructure/Persistence/DatabaseInitializer.cs`<br>`src/ShopFlow.Api/Program.cs`<br>`src/ShopFlow.Api/Extensions/ServiceCollectionExtensions.cs`<br>`tests/ShopFlow.Api.IntegrationTests/Tests/HealthTests.cs` |
