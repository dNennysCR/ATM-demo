# **Architecture Overview**
```
┌─────────────────────────────────────────────────────────────┐
│                       Blazor WASM UI                        │
│       (Shares C# Request/Response DTOs with API)            │
└──────────────────────────────┬──────────────────────────────┘
                               │ HTTP POST / GET + Idempotency Header
                               ▼
┌──────────────────────────────────────────────────────────────┐
│               FastEndpoints (REPR Pattern)                   │
│                                                              │
│ [ Deposit ]  [ Withdraw ]  [ Transfer ]  [ History / Balance]│
│ ├── Req/Resp ├── Req/Resp  ├── Req/Resp  ├── Req/Resp        │
│ ├── Valid.   ├── Valid.    ├── Valid.    └── Query Logic     │
│ └── Logic    └── Logic     └── Logic                         │
└──────────────────────────────┬───────────────────────────────┘
                               │ Direct Entity Operations
                               ▼
┌─────────────────────────────────────────────────────────────┐
│            Rich Domain Model + Immutable Ledger             │
│   (Account encapsulating balance logic, Ledger for audit)   │
└──────────────────────────────┬──────────────────────────────┘
                               │ Atomic ACID Transactions
                               ▼
┌─────────────────────────────────────────────────────────────┐
│                 SQLite In-Memory Database                   │
│     (Single relational DB ensuring foreign keys & SQL)      │
└──────────────────────────────┬──────────────────────────────┘
```

# **Technology Stack**
- c# .NET 10
  - Architectural Style: Vertical Slice Architecture (VSA) enforcing the REPR (Request-Endpoint-Response) pattern.
  - API Framework: FastEndpoints
  - Validation: FluentValidation
- Blazor WebAssembly (WASM)
- Database Engine: SQLite In-Memory
  - ORM: Entity Framework Core (EF Core)
- Additional Patterns: 
  - Idempotency Protection: Custom Middleware / Pre-processor scanning for X-Idempotency-Key headers to guarantee single-execution safety during network retries.
  - Concurrency Locking: EF Core Optimistic Concurrency (RowVersion token) to prevent race conditions during concurrent account operations.
  - Audit Trail: Immutable Ledger Pattern (append-only transaction history).