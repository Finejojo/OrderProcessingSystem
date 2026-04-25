# Order Processing System

A production-grade order processing backend built with .NET 8 / ASP.NET Core Minimal API and clean architecture.

## Quick Start

### Option A — API in Docker (requires SQL Server running on host)

```bash
docker compose up --build
```

The API container connects to your local SQL Server via `host.docker.internal,1433`. Update the `ConnectionStrings__DefaultConnection` value in `docker-compose.yml` to match your SQL Server credentials.

- Swagger UI: `http://localhost:8080/swagger`
- API base: `http://localhost:8080`

### Option B — Run locally

```bash
dotnet run --project src/OrderProcessing.Api
```

- Swagger UI: `http://localhost:5285/swagger`
- API base: `http://localhost:5285`

On first run, EF Core migrations are applied automatically and the database is seeded with 5 sample products.

### Run tests

```bash
dotnet test
```

> Unit tests use an in-memory database. The concurrency tests in `PlaceOrderConcurrencyTests` require a live SQL Server (they are skipped gracefully if the server is unreachable).

---

## Architecture

```
OrderProcessingSystem/
├── src/
│   ├── OrderProcessing.Domain          # Entities, exceptions — no dependencies
│   ├── OrderProcessing.Application     # Use cases, DTOs, interfaces, events
│   ├── OrderProcessing.Infrastructure  # EF Core, repositories, migrations, background jobs
│   │   └── BackgroundJobs/             # OrderEventQueue (Channel), OrderEventProcessor
│   └── OrderProcessing.Api             # Minimal API endpoints, middleware, Program.cs
└── tests/
    └── OrderProcessing.Tests
        ├── Orders/                     # Handler and concurrency tests
        └── BackgroundJobs/             # OrderEventProcessor tests
```

Dependency rule: Domain ← Application ← Infrastructure ← Api. Application and Domain never reference infrastructure or framework code.

---

## API Endpoints

| Method | Path                | Description               |
|--------|---------------------|---------------------------|
| GET    | `/api/products`     | List products with stock  |
| POST   | `/api/orders`       | Place a new order         |
| GET    | `/api/orders/{id}`  | Get order by ID           |

### Place Order — example request

```json
POST /api/orders
{
  "customerEmail": "alice@example.com",
  "idempotencyKey": "order-20240424-001",
  "items": [
    { "productId": "<uuid>", "quantity": 2 },
    { "productId": "<uuid>", "quantity": 1 }
  ]
}
```

**Responses:**
- `201 Created` — order placed, returns `OrderResponse`
- `400 Bad Request` — validation failure (empty items, zero quantity)
- `404 Not Found` — product does not exist
- `409 Conflict` — insufficient stock, or concurrent modification

---

## Key Design Decisions

### Concurrency — optimistic locking via `RowVersion`

SQL Server's `rowversion` column is mapped as EF Core's concurrency token on `Product`. When two concurrent requests both read a product and both try to deduct stock, the second `SaveChanges` sees the row was already modified and throws `DbUpdateConcurrencyException`. `PlaceOrderHandler` retries up to 3 times, reloading fresh stock values each time. This prevents overselling without holding row locks across the HTTP request lifetime.

**Why not pessimistic locking (`UPDLOCK`)?** Pessimistic locks block concurrent readers and do not compose well with connection pooling and async code. Optimistic concurrency is appropriate here because stock conflicts are expected to be rare in practice.

### Idempotency

Every `POST /api/orders` may optionally include an `IdempotencyKey`. If the key is already in the database, the handler returns the existing order without re-processing. This makes client retries (network errors, timeouts) safe — the order is placed exactly once. The key has a unique index in the database to enforce this at the storage level.

### Background event processing

After an order is committed to the database, an `OrderPlacedEvent` is placed on an in-process `Channel<T>` and the HTTP response returns immediately — the caller is not blocked by downstream processing.

A dedicated `OrderEventProcessor` (`BackgroundService`) drains the channel and fans the event out to three handlers:

1. `PaymentProcessingHandler` — simulates a payment gateway call
2. `InventoryUpdateHandler` — logs per-line stock deduction confirmation
3. `NotificationHandler` — simulates sending a confirmation email

If a handler throws, the processor retries up to 3 times with exponential backoff (2 s, 4 s). If all retries are exhausted, the order is marked `Failed` in the database so its state always reflects reality.

**Why `Channel<T>` over a message broker?** A `Channel<T>` adds no infrastructure dependency, survives typical transient failures via the retry loop, and keeps the deployment simple. The trade-off is that events held in the channel are lost if the process crashes before they are processed (see Trade-offs below).

### Three independent retry layers

| Layer | Mechanism | Covers |
|---|---|---|
| SQL Server connection | `EnableRetryOnFailure(3)` | Transient network errors |
| Inventory write | `PlaceOrderHandler` retry loop | `DbUpdateConcurrencyException` |
| Event processing | `OrderEventProcessor` exponential backoff | Handler failures |

### CQRS with MediatR

Commands mutate state (`PlaceOrder`), queries are read-only (`GetOrder`, `GetProducts`). Queries use `AsNoTracking()` where appropriate. This separation keeps the model clean and makes it straightforward to add a read-side cache later without touching command logic.

### Error handling

A single `ExceptionMiddleware` converts domain and EF exceptions to RFC 7807 `ProblemDetails` responses:

| Exception | HTTP status |
|---|---|
| `ProductNotFoundException` | 404 |
| `InsufficientStockException` | 409 |
| `DomainException` | 400 |
| `DbUpdateConcurrencyException` (retries exhausted) | 409 |
| Everything else | 500 |

---

## Trade-offs and Assumptions

- **No authentication.** JWT / API-key auth would be a thin middleware layer and was out of scope.
- **In-process queue, not a message broker.** RabbitMQ or Azure Service Bus would make event delivery durable across process restarts. With `Channel<T>`, events that are enqueued but not yet processed are lost on a crash. An outbox pattern would close this gap without requiring external infrastructure, and is the natural next step.
- **Background processor retries but does not dead-letter.** Orders that exhaust all retries are marked `Failed` in the database. A real system would route these to a dead-letter store for manual inspection or reprocessing.
- **EF Core over raw SQL.** Gives migrations, change tracking, and optimistic concurrency for free. For extreme read throughput a thin Dapper query layer on the read side would be reasonable.
- **`RowVersion` initialized to `[]` in `Product.Create`.** SQL Server auto-manages this column; the empty array only satisfies the in-memory EF provider used in unit tests.
- **Concurrency tests hit a real SQL Server.** The in-memory provider does not enforce `RowVersion`, so `PlaceOrderConcurrencyTests` connects to the same SQL Server used for development. The test class cleans up its own data via `IAsyncLifetime`.

---

## Running the full flow manually

```bash
# 1. Get products (copy an id from the response)
curl http://localhost:5285/api/products

# 2. Place an order
curl -X POST http://localhost:5285/api/orders \
  -H "Content-Type: application/json" \
  -d '{
    "customerEmail": "test@example.com",
    "idempotencyKey": "demo-001",
    "items": [
      { "productId": "<product-guid>", "quantity": 2 }
    ]
  }'

# 3. Fetch the created order
curl http://localhost:5285/api/orders/<order-id>
```

When using Docker Compose, replace port `5285` with `8080`.
