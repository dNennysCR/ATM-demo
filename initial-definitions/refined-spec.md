# TECHNICAL SPECIFICATION: WEB-BASED ATM APPLICATION (REFINED)
**Target Audience**: AI Coding Assistants / Senior Developers  
**Purpose**: Executable technical specification for generating a production-grade, maintainable ATM web application showcasing modern .NET architectural patterns.  
**Status**: Phase 1 (Core Feature Development)

---

## **1. Project Overview & Scope**

Build a single-user Web-Based ATM Application that allows a user to manage two pre-configured bank accounts (e.g., Checking and Savings).

**Functional Core**
* Account Overview: Display real-time account balances and transaction history for both accounts.
* Deposit Funds: Add money to a specified account.
* Withdraw Funds: Deduct money from a specified account with sufficient balance enforcement.
* Transfer Funds: Move funds atomically between the two accounts.

**Out of Scope**
* User authentication / authorization / multi-tenancy (System assumes single context).
* Physical ATM hardware integration (cash dispensers, card readers).
* Testing: Unit and integration testing is deferred to a second phase.
* Observability/Logging: Deferred to phase 2.
* API Documentation (Swagger/OpenAPI): Deferred to phase 2.

---

## **2. Technology Stack & Constraints**

| Layer | Technology / Standard | Usage Rule |
| :--- | :--- | :--- |
| Framework | .NET 10.0+ / C# 13 | Top-level statements, modern pattern matching, nullability enabled. |
| Architecture | Vertical Slice Architecture (VSA) | Organized by use-cases, using REPR (Request-Endpoint-Response). |
| API Framework | FastEndpoints | Isolated endpoint files; no traditional MVC Controllers. |
| Validation | FluentValidation | Auto-wired into FastEndpoints request pipeline. |
| Frontend UI | Blazor WebAssembly (WASM) | Modern C# client SPA sharing DTO contracts directly with backend. |
| Database | SQLite In-Memory | Connection string `DataSource=:memory:`. Must maintain an open connection to preserve data during application lifecycle. **Note**: Data is ephemeral and resets on app restart (intentional for demo/testing). |
| ORM | EF Core 10 | Relational mapping, migrations, optimistic locking. |
| Error Format | RFC 7807 (ProblemDetails) | Standardized JSON output for all API errors and domain rule failures. |

**Local Development Environment**  
Requires:
- .NET 10 SDK (https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio 2022 (v17.10+) or VS Code with C# extensions

---

## **3. System Architecture & Project Structure**

The project MUST follow a unified, feature-driven directory layout:

```
src/
├── ATM.Contracts/                       <-- Shared contracts (Blazor + API)
│   ├── Dtos/
│   │   ├── AccountDto.cs
│   │   ├── TransactionRecordDto.cs
│   │   ├── Requests/
│   │   │   ├── DepositRequest.cs
│   │   │   ├── WithdrawRequest.cs
│   │   │   └── TransferRequest.cs
│   │   └── Responses/
│   │       └── AccountOverviewResponse.cs
│   │
│   └── Constants/
│       └── ErrorCodes.cs                <-- Shared error code constants
│
├── ATM.Api/                             <-- Backend Web API
│   ├── Features/
│   │   ├── Accounts/                    <-- Domain Models & Shared Context
│   │   │   ├── Account.cs               <-- Aggregate Root
│   │   │   ├── AccountType.cs           <-- Enum: Checking, Savings
│   │   │   ├── TransactionRecord.cs     <-- Immutable Ledger Entity
│   │   │   ├── TransactionType.cs       <-- Enum: Deposit, Withdrawal, TransferIn, TransferOut
│   │   │   ├── AppDbContext.cs
│   │   │   └── DbSeeder.cs              <-- Seed initial accounts
│   │   │
│   │   ├── Deposit/                     <-- Feature Slice
│   │   │   ├── DepositEndpoint.cs
│   │   │   ├── DepositValidator.cs
│   │   │   └── DepositHandler.cs
│   │   │
│   │   ├── Withdraw/                    <-- Feature Slice
│   │   │   ├── WithdrawEndpoint.cs
│   │   │   ├── WithdrawValidator.cs
│   │   │   └── WithdrawHandler.cs
│   │   │
│   │   ├── Transfer/                    <-- Feature Slice
│   │   │   ├── TransferEndpoint.cs
│   │   │   ├── TransferValidator.cs
│   │   │   └── TransferHandler.cs
│   │   │
│   │   └── GetOverview/                 <-- Feature Slice
│   │       ├── GetOverviewEndpoint.cs
│   │       └── GetOverviewHandler.cs
│   │
│   ├── Infrastructure/
│   │   ├── Idempotency/
│   │   │   ├── IdempotencyPreProcessor.cs
│   │   │   ├── IdempotencyCache.cs      <-- In-memory cache implementation
│   │   │   └── IdempotencyCacheOptions.cs
│   │   │
│   │   └── Middleware/
│   │       └── GlobalExceptionMiddleware.cs
│   │
│   └── Program.cs
│
└── ATM.Client/                          <-- Blazor WASM Frontend
    ├── App.razor
    ├── MainLayout.razor                 <-- Main layout component
    │
    ├── Pages/
    │   ├── Index.razor                  <-- Account selection / overview page
    │   ├── AccountOverview.razor         <-- Selected account details
    │   ├── Modals/
    │   │   ├── DepositModal.razor
    │   │   ├── WithdrawModal.razor
    │   │   └── TransferModal.razor
    │   │
    │   └── Components/
    │       ├── AccountSelector.razor     <-- Checking/Savings toggle
    │       ├── TransactionHistory.razor  <-- Recent 10 transactions
    │       └── BalanceDisplay.razor
    │
    ├── Services/
    │   ├── AtmApiClient.cs               <-- HTTP client + idempotency handling
    │   ├── IdempotencyService.cs         <-- Generate & manage idempotency keys
    │   └── NotificationService.cs        <-- Toast/error messages
    │
    └── Models/
        └── ClientModels.cs               <-- Local state/enums
```

---

## **4. Domain & Data Specification**

### Data Entities & Invariants

**1. Account (Aggregate Root)**
- **Id** (Guid, Primary Key)
- **AccountType** (enum: Checking = 1, Savings = 2)
- **AccountNumber** (string, Required, Unique, Format: `ACC-XXXXX` where X = alphanumeric; e.g., `ACC-12345`)
- **Balance** (decimal, Non-negative, Precision: 2 decimal places representing USD cents)
- **CreatedAtUtc** (DateTimeOffset, Immutable)
- **RowVersion** (byte[], Concurrency Token / `[Timestamp]`)

**Domain Rules:**
- `Deposit(decimal amount)`: Amount must be `> 0.00`. Updates Balance atomically.
- `Withdraw(decimal amount)`: Amount must be `> 0.00`. Balance must be `≥ amount`. Updates Balance atomically.
- Direct modification of Balance from outside the entity is forbidden; all mutations via domain methods only.
- Account balances are immutable once persisted during concurrent requests (enforced via optimistic locking).

---

**2. TransactionRecord (Immutable Ledger)**
- **Id** (Guid, Primary Key)
- **AccountId** (Guid, Foreign Key to Account, Required)
- **Type** (enum: Deposit = 1, Withdrawal = 2, TransferIn = 3, TransferOut = 4)
- **Amount** (decimal, Positive, Precision: 2 decimal places)
- **SourceAccountId** (Guid?, Optional; populated for TransferOut/TransferIn)
- **TargetAccountId** (Guid?, Optional; populated for TransferOut/TransferIn)
- **Description** (string, max 500 chars; user-facing transaction note)
- **TimestampUtc** (DateTimeOffset, Auto-populated server-side at record creation)

**Invariants:**
- TransactionRecords are immutable once created (never updated or deleted).
- All amounts stored as-is; no currency conversion logic in phase 1.

---

### Database Seeding Rules

On application startup (Program.cs), **if the database is empty**, automatically seed two default accounts:
- **Checking Account**: AccountNumber = `ACC-00001`, Initial Balance = `$1,000.00`
- **Savings Account**: AccountNumber = `ACC-00002`, Initial Balance = `$5,000.00`

**Seeding Behavior:**
- Run seeding logic only once during app initialization via `DbSeeder.SeedInitialDataAsync()`.
- If accounts already exist, skip seeding (idempotent operation).
- **Rationale**: In-memory SQLite resets on app restart, making this seeding safe and predictable for demos and local testing.

---

## **5. Non-Functional & Reliability Requirements**

### A. Idempotency Protection

**Requirement:**  
All mutation requests (POST /deposit, POST /withdraw, POST /transfer) MUST support idempotency via the `X-Idempotency-Key` HTTP Header (UUID/GUID format).

**Implementation:**
- A FastEndpoints Pre-Processor intercepts incoming mutation requests and examines the `X-Idempotency-Key` header.
- **Cache Lookup**: Check if the key exists in the in-memory `IdempotencyCache`.
  - **If found**: Short-circuit and return the cached HTTP response (including status code and body).
  - **If new**: Proceed with request execution, cache the response (status + body) under the key, and return to client.
- **Cache Policy**:
  - TTL: 1 hour (configurable via `IdempotencyCacheOptions.ExpirationMinutes`)
  - Max entries: 10,000 (configurable; evict least-recently-used on overflow)
  - Scope: Per application instance (in-memory only; not distributed)

**Client Responsibility (Blazor Frontend):**
- Generate a UUID/GUID idempotency key once per user action (deposit, withdraw, transfer).
- Include it in every mutation request as `X-Idempotency-Key` header.
- Retry failed requests using the same key; backend will deduplicate.
- Store key temporarily (in-session memory) to retry within the same HTTP session.

---

### B. Concurrency Control

**Requirement:**  
Implement Optimistic Concurrency Control on the Account aggregate using EF Core's `IsRowVersion()` (SQL Server TIMESTAMP or SQLite AUTOINCREMENT + version field).

**Behavior:**
- Every Account has a `RowVersion` (byte[] / timestamp field) that increments on every modification.
- When a mutation endpoint (Deposit, Withdraw, Transfer) loads an Account and modifies it, EF Core compares the loaded RowVersion against the current database value before UPDATE.
- **If mismatch** (concurrent modification detected): EF Core raises `DbUpdateConcurrencyException`.

**Error Handling:**
- Catch `DbUpdateConcurrencyException` in the endpoint.
- Respond with HTTP **409 Conflict** + ProblemDetails:
  ```json
  {
    "type": "https://api.example.com/errors/concurrency-conflict",
    "title": "Concurrency Conflict",
    "status": 409,
    "detail": "The account was modified by another request. Please retry.",
    "errorCode": "CONCURRENCY_CONFLICT"
  }
  ```
- **Client Retry Strategy**: Blazor frontend catches HTTP 409 and automatically retries up to 3 times with exponential backoff (100ms, 200ms, 400ms).

---

### C. Transactional Integrity

**Requirement:**  
Multi-entity updates (Transfer) MUST be wrapped in an explicit EF Core database transaction.

**Implementation:**
```csharp
using var transaction = await dbContext.Database.BeginTransactionAsync();
try
{
    // Withdraw from source
    // Deposit to target
    // Record both TransactionRecords
    await dbContext.SaveChangesAsync();
    await transaction.CommitAsync();
}
catch
{
    await transaction.RollbackAsync();
    throw;
}
```

**Guarantees:**
- If any part fails, the entire transfer is rolled back (all-or-nothing semantics).
- No partial state is persisted (ACID compliance).
- Combined with idempotency, ensures Transfer operations are safe under retry.

---

## **6. API Specification**

### Endpoint: POST /api/accounts/deposit

**Request:**
```json
{
  "accountId": "550e8400-e29b-41d4-a716-446655440000",
  "amount": 250.50
}
```

**Request Headers:**
- `X-Idempotency-Key`: UUID (required)
- `Content-Type`: application/json

**Validation Rules:**
- `accountId`: Required, must be a valid GUID, must exist in database
- `amount`: Required, must be `> 0.00`, max 2 decimal places

**Success Response (200 OK):**
```json
{
  "accountId": "550e8400-e29b-41d4-a716-446655440000",
  "accountType": "Checking",
  "accountNumber": "ACC-00001",
  "newBalance": 1250.50,
  "transactionId": "660e8400-e29b-41d4-a716-446655440001",
  "description": "Deposit"
}
```

**Error Responses:**
- **400 Bad Request**: Validation failed (amount ≤ 0, invalid GUID, etc.)
  - Error Code: `VALIDATION_ERROR`
- **404 Not Found**: Account not found
  - Error Code: `ACCOUNT_NOT_FOUND`
- **409 Conflict**: Concurrent modification (optimistic locking failed)
  - Error Code: `CONCURRENCY_CONFLICT`
- **500 Internal Server Error**: Unexpected error
  - Error Code: `INTERNAL_ERROR`

---

### Endpoint: POST /api/accounts/withdraw

**Request:**
```json
{
  "accountId": "550e8400-e29b-41d4-a716-446655440000",
  "amount": 100.00
}
```

**Request Headers:**
- `X-Idempotency-Key`: UUID (required)
- `Content-Type`: application/json

**Validation Rules:**
- `accountId`: Required, must be valid GUID, must exist
- `amount`: Required, must be `> 0.00`, max 2 decimal places
- **Domain Rule**: `balance >= amount` (sufficient funds)

**Success Response (200 OK):**
```json
{
  "accountId": "550e8400-e29b-41d4-a716-446655440000",
  "accountType": "Checking",
  "accountNumber": "ACC-00001",
  "newBalance": 900.00,
  "transactionId": "660e8400-e29b-41d4-a716-446655440002",
  "description": "Withdrawal"
}
```

**Error Responses:**
- **400 Bad Request**: Validation failed or insufficient funds
  - Error Codes: `VALIDATION_ERROR`, `INSUFFICIENT_FUNDS`
- **404 Not Found**: Account not found
  - Error Code: `ACCOUNT_NOT_FOUND`
- **409 Conflict**: Concurrent modification
  - Error Code: `CONCURRENCY_CONFLICT`
- **500 Internal Server Error**
  - Error Code: `INTERNAL_ERROR`

---

### Endpoint: POST /api/accounts/transfer

**Request:**
```json
{
  "sourceAccountId": "550e8400-e29b-41d4-a716-446655440000",
  "targetAccountId": "550e8400-e29b-41d4-a716-446655440003",
  "amount": 500.00
}
```

**Request Headers:**
- `X-Idempotency-Key`: UUID (required)
- `Content-Type`: application/json

**Validation Rules:**
- `sourceAccountId`: Required, valid GUID, must exist
- `targetAccountId`: Required, valid GUID, must exist, must be different from sourceAccountId
- `amount`: Required, must be `> 0.00`, max 2 decimal places
- **Domain Rule**: `sourceAccount.balance >= amount`

**Success Response (200 OK):**
```json
{
  "transferId": "770e8400-e29b-41d4-a716-446655440004",
  "sourceAccountId": "550e8400-e29b-41d4-a716-446655440000",
  "sourceNewBalance": 500.00,
  "targetAccountId": "550e8400-e29b-41d4-a716-446655440003",
  "targetNewBalance": 5500.00,
  "amount": 500.00,
  "description": "Transfer"
}
```

**Error Responses:**
- **400 Bad Request**: Validation failed, insufficient funds, or accounts are identical
  - Error Codes: `VALIDATION_ERROR`, `INSUFFICIENT_FUNDS`, `SAME_ACCOUNT_TRANSFER`
- **404 Not Found**: Source or target account not found
  - Error Code: `ACCOUNT_NOT_FOUND`
- **409 Conflict**: Concurrent modification
  - Error Code: `CONCURRENCY_CONFLICT`
- **500 Internal Server Error**
  - Error Code: `INTERNAL_ERROR`

**Transaction Behavior:**
- Executes withdrawal from source and deposit to target within a single ACID database transaction.
- Records `TransferOut` entry on source account ledger.
- Records `TransferIn` entry on target account ledger.
- If any step fails, entire transfer rolls back.

---

### Endpoint: GET /api/accounts/overview

**Request:**
```
GET /api/accounts/overview
```

**Query Parameters:** None (retrieves all accounts)

**Success Response (200 OK):**
```json
{
  "accounts": [
    {
      "id": "550e8400-e29b-41d4-a716-446655440000",
      "accountType": "Checking",
      "accountNumber": "ACC-00001",
      "balance": 1250.50,
      "transactions": [
        {
          "id": "660e8400-e29b-41d4-a716-446655440001",
          "type": "Deposit",
          "amount": 250.50,
          "description": "Deposit",
          "timestampUtc": "2026-07-27T14:30:00Z"
        },
        {
          "id": "660e8400-e29b-41d4-a716-446655440002",
          "type": "TransferIn",
          "amount": 100.00,
          "description": "Transfer from ACC-00002",
          "sourceAccountId": "550e8400-e29b-41d4-a716-446655440003",
          "timestampUtc": "2026-07-27T14:25:00Z"
        }
      ]
    },
    {
      "id": "550e8400-e29b-41d4-a716-446655440003",
      "accountType": "Savings",
      "accountNumber": "ACC-00002",
      "balance": 5400.00,
      "transactions": [
        {
          "id": "660e8400-e29b-41d4-a716-446655440003",
          "type": "TransferOut",
          "amount": 100.00,
          "description": "Transfer to ACC-00001",
          "targetAccountId": "550e8400-e29b-41d4-a716-446655440000",
          "timestampUtc": "2026-07-27T14:25:00Z"
        }
      ]
    }
  ]
}
```

**Transaction History:**
- Returns up to **10 most recent transactions** per account, ordered by timestamp (descending).
- **Future Expansion**: Implement pagination (limit, offset) in phase 2 if needed.

**Error Responses:**
- **500 Internal Server Error**
  - Error Code: `INTERNAL_ERROR`

---

## **7. Frontend (Blazor WASM) Specification**

### Navigation & Account Selection

**Main Layout** (`MainLayout.razor`):
- Header with app title: "ATM Application"
- Account selector dropdown/toggle (Checking ↔ Savings)
- Current account balance display

**Index Page** (`Index.razor`):
- Displays selected account type (Checking or Savings)
- Renders `AccountOverview` component for the selected account

---

### Account Overview Component

**Components/AccountOverview.razor**:
- Display current balance (large, prominent)
- Three action buttons: Deposit, Withdraw, Transfer
- Transaction History section (displays 10 most recent)

**Transaction History**:
- Table showing: Transaction Type, Amount, Description, Timestamp
- Sorted by timestamp (newest first)

---

### Modal Components

**DepositModal.razor**:
- Input field: Amount (decimal, min 0.01)
- Submit button: "Deposit"
- On submit:
  1. Generate idempotency key (UUID)
  2. Call `POST /api/accounts/deposit`
  3. Show success toast or error notification
  4. Refresh account overview
  5. Close modal

**WithdrawModal.razor**:
- Input field: Amount (decimal, min 0.01)
- Submit button: "Withdraw"
- Behavior: Same as Deposit; validate sufficient funds server-side

**TransferModal.razor**:
- Input field: Amount (decimal, min 0.01)
- Dropdown/selector: Target account (auto-populated with the other account)
- Submit button: "Transfer"
- Behavior: Same as Deposit; validate source account != target

---

### Error Handling & Notifications

**Global Notification Service** (`Services/NotificationService.cs`):
- Toast/alert component for success and error messages
- Display error codes and user-friendly descriptions
- Auto-dismiss success messages after 3 seconds
- Manual dismiss for errors

**Retry Logic**:
- On HTTP 409 (Concurrency Conflict): Auto-retry up to 3 times with exponential backoff
- On other errors: Display error message; allow user to retry manually

---

### Idempotency Service

**Services/IdempotencyService.cs**:
- Generate and store idempotency keys (UUID)
- Retrieve key for retry operations
- Clear expired keys periodically

---

## **8. Error Codes & HTTP Status Mappings**

| Error Code | HTTP Status | Scenario |
| :--- | :--- | :--- |
| `VALIDATION_ERROR` | 400 | Input validation failed (amount ≤ 0, invalid format, etc.) |
| `ACCOUNT_NOT_FOUND` | 404 | Referenced account does not exist |
| `INSUFFICIENT_FUNDS` | 400 | Withdrawal/transfer amount exceeds account balance |
| `SAME_ACCOUNT_TRANSFER` | 400 | Transfer source and target are the same account |
| `CONCURRENCY_CONFLICT` | 409 | Optimistic locking failed; account was modified concurrently |
| `INTERNAL_ERROR` | 500 | Unexpected server error |

**ProblemDetails Schema** (RFC 7807):
```json
{
  "type": "https://api.example.com/errors/[ERROR_CODE]",
  "title": "[HTTP Status Text]",
  "status": 400,
  "detail": "[User-friendly error message]",
  "errorCode": "[ERROR_CODE]",
  "traceId": "[correlation-id-for-debugging]"
}
```

---

## **9. CORS & Frontend-Backend Communication**

**Backend CORS Configuration** (`Program.cs`):
- Allow requests from the Blazor WASM frontend origin (localhost:5001 for dev, configurable for prod)
- Allow methods: GET, POST
- Allow headers: Content-Type, X-Idempotency-Key
- Credentials: Include (if using cookies for sessions in future phases)

**Client HTTP Configuration** (`AtmApiClient.cs`):
- Base URL: `https://localhost:5000` (dev), configurable via environment
- Default headers: Content-Type, X-Idempotency-Key (set by IdempotencyService)
- Timeout: 30 seconds per request

---

## **10. Data Persistence & Decimal Precision**

**Decimal Handling:**
- All monetary amounts use .NET `decimal` type (128-bit, precise to 28-29 decimal digits)
- Database storage: `DECIMAL(18, 2)` (SQL standard for USD cents)
- JSON serialization: Preserve 2 decimal places (e.g., `100.50`, not `100.5`)
- Validation: Reject amounts with > 2 decimal places (e.g., `100.505` → validation error)

**Currency:**
- Phase 1 assumes USD only; no currency conversion logic
- All balances and amounts represent USD dollars with cents precision

---

## **11. Quality & Acceptance Criteria**

1. **Architecture Separation**: Feature logic resides exclusively inside its respective slice under Features/.
2. **Zero Code Duplication**: Contracts and Request/Response DTOs are shared between ATM.Api and ATM.Client via ATM.Contracts.
3. **Robust Error Handling**: All domain exceptions (e.g., InsufficientFundsException) map to RFC 7807 responses (HTTP 400 Bad Request or 409 Conflict).
4. **Data Consistency**: Negative balances are impossible under concurrent load or network failure.
5. **Idempotency**: Retrying the same request (same idempotency key) returns identical result without side effects.
6. **Transactional Integrity**: Multi-step operations (Transfer) are all-or-nothing.
7. **Concurrency Control**: Concurrent modifications are detected and handled gracefully (HTTP 409).
8. **Decimal Precision**: All monetary amounts are accurate to cents; no floating-point rounding errors.
9. **Responsive Frontend**: Blazor components render quickly; async API calls do not block UI.
10. **Graceful Error Recovery**: Client automatically retries on transient errors (409); manual retry available for permanent errors.

---

## **12. Deployment & Local Development**

### Local Development Setup

```bash
# Clone repository
git clone <repo-url>
cd atm-demo

# Restore dependencies
dotnet restore

# Run the application
cd src/ATM.Api
dotnet run

# Frontend auto-runs via Blazor WASM (accessible at https://localhost:5001)
```

### Configuration

**appsettings.json** (ATM.Api):
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "DataSource=:memory:"
  },
  "Idempotency": {
    "ExpirationMinutes": 60,
    "MaxCacheSize": 10000
  },
  "Cors": {
    "AllowedOrigins": ["https://localhost:5001"]
  }
}
```

### Deployment Targets (Phase 2)
- Azure App Service (.NET 10 runtime)
- Docker containerization
- Environment-specific configs (dev, staging, prod)

---

## **Summary of Changes from Initial Spec**

| Area | Change |
| :--- | :--- |
| Database Seeding | Clarified in-memory ephemeral behavior and seeding idempotence |
| Frontend Structure | Added routing, account selector, modal organization, components |
| Error Codes | Defined specific error codes and HTTP status mappings |
| Idempotency Cache | Added TTL, max size, and eviction policy |
| X-Idempotency-Key | Clarified scope (mutation requests only) and client strategy |
| CORS | Explicit configuration for frontend-backend communication |
| Concurrency Retry | Added client-side retry logic with exponential backoff |
| Decimal Precision | Defined storage format and validation rules |
| Account Number | Format specified as ACC-XXXXX |
| Pagination | Noted as future expansion in phase 2 |
| Local Development | Added setup instructions and config examples |
| Deployment | Added section for future phases (containerization, cloud targets) |

