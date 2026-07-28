# TECHNICAL SPECIFICATION: WEB-BASED ATM APPLICATION
**Target Audience**: AI Coding Assistants / Senior Developers
**Purpose**: Executable technical specification for generating a production-grade, maintainable ATM web application showcasing modern .NET architectural patterns.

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

## **2. Technology Stack & Constraints**
| Layer | Technology / Standard | Usage Rule |
| :--- | :--- | :--- |
| Framework | .NET 10 / C# 13 | Top-level statements, modern pattern matching, nullability enabled. |
| Architecture | Vertical Slice Architecture (VSA) | Organized by use-cases, using REPR (Request-Endpoint-Response). |
| API Framework | FastEndpoints | Isolated endpoint files; no traditional MVC Controllers. |
| Validation | FluentValidation | Auto-wired into FastEndpoints request pipeline. |
| Frontend UI | Blazor WebAssembly (WASM) | Modern C# client SPA sharing DTO contracts directly with backend. |
| Database | SQLite In-Memory | Connection string DataSource=:memory:. Must maintain an open connection to preserve data during application lifecycle. |
| ORM | EF Core 10 | Relational mapping, migrations, optimistic locking. |
| Error Format | RFC 7807 (ProblemDetails) | Standardized JSON output for all API errors and domain rule failures. |


## **3. System Architecture & Project Structure**
The project MUST follow a unified, feature-driven directory layout:
```
src/
├── Shared/
├── ATM.Contracts/                       <-- Shared contracts (Blazor + API)
│   ├── Dtos/
│   │   ├── AccountDto.cs
│   │   ├── TransactionRecordDto.cs
│   │   └── Requests...
│   
├── ATM.Api/                             <-- Backend Web API
│   ├── Features/
│   │   ├── Accounts/                    <-- Domain Models & Shared Context
│   │   │   ├── Account.cs               <-- Aggregate Root
│   │   │   ├── TransactionRecord.cs     <-- Immutable Ledger Entity
│   │   │   └── AppDbContext.cs
│   │   │
│   │   ├── Deposit/                     <-- Feature Slice
│   │   │   ├── DepositEndpoint.cs
│   │   │   ├── DepositRequest.cs
│   │   │   └── DepositValidator.cs
│   │   │
│   │   ├── Withdraw/                    <-- Feature Slice
│   │   │   ├── WithdrawEndpoint.cs
│   │   │   ├── WithdrawRequest.cs
│   │   │   └── WithdrawValidator.cs
│   │   │
│   │   ├── Transfer/                    <-- Feature Slice
│   │   │   ├── TransferEndpoint.cs
│   │   │   ├── TransferRequest.cs
│   │   │   └── TransferValidator.cs
│   │   │
│   │   └── GetHistory/                  <-- Feature Slice
│   │       ├── GetHistoryEndpoint.cs
│   │       └── GetHistoryResponse.cs
│   │
│   ├── Infrastructure/
│   │   ├── Idempotency/
│   │   │   └── IdempotencyPreProcessor.cs
│   │   └── Middleware/
│   │       └── GlobalExceptionMiddleware.cs
│   │
│   └── Program.cs
│
└── ATM.Client/                          <-- Blazor WASM Frontend
    ├── Pages/
    │   ├── Overview.razor
    │   ├── DepositModal.razor
    │   ├── WithdrawModal.razor
    │   └── TransferModal.razor
    └── Services/
        └── AtmApiClient.cs
```

## **4. Domain & Data Specification**

### Data Entities & Invariants
__1. Account (Aggregate Root)__
- Id (Guid, Primary Key)
- AccountType (enum: Checking = 1, Savings = 2)
- AccountNumber (string, Required, Unique)
- Balance (decimal, Non-negative)
- RowVersion (byte[], Concurrency Token / [Timestamp])

__Domain Rules:__
- Deposit(decimal amount): Amount must be $> 0$. Updates Balance.
- Withdraw(decimal amount): Amount must be $> 0$. Balance must be $\ge \text{amount}$.
- Direct modification of Balance from outside the entity is forbidden.

__2. TransactionRecord (Immutable Ledger)__
- Id (Guid, Primary Key)
- AccountId (Guid, Foreign Key to Account)
- Type (enum: Deposit, Withdrawal, TransferIn, TransferOut)
- Amount (decimal, Positive)
- SourceAccountId (Guid?, Optional)
- TargetAccountId (Guid?, Optional)
- Description (string)
- TimestampUtc (DateTimeOffset, Auto-populated)

__Database Seeding Rules__
On application startup (Program.cs), automatically seed two default accounts if the database is empty:
- Checking Account: Initial Balance = $1,000.00
- Savings Account: Initial Balance = $5,000.00

## **5. Non-Functional & Reliability Requirements**
**A. Idempotency Protection**
* All mutation requests (Deposit, Withdraw, Transfer) MUST support an HTTP Header: X-Idempotency-Key (Guid).
 * A FastEndpoints Pre-Processor or custom Middleware intercepts incoming requests:
  * Check if the key exists in an in-memory execution cache.
  * If key exists and request matches, short-circuit and return the cached HTTP response.
  * If key is new, execute request and cache the response under the key.

**B. Concurrency Control**
* Implement Optimistic Concurrency on Account using EF Core IsRowVersion().
* If concurrent requests attempt to mutate the balance simultaneously, catch DbUpdateConcurrencyException and return HTTP 409 (Conflict) with ProblemDetails.

**C. Transactional Integrity**
* Multi-entity updates (such as Transfer) MUST be wrapped in an explicit EF Core database transaction (using var tx = await dbContext.Database.BeginTransactionAsync()).
* Roll back completely if any part of the operation fails.

## **6. Endpoints Specification (API)**

### 1. POST /api/accounts/deposit
- Request: { AccountId: Guid, Amount: decimal }
- Validation: AccountId required; Amount > 0.
- Behavior: Adds amount to target account balance; records TransactionRecord (Deposit).

### 2. POST /api/accounts/withdraw
- Request: { AccountId: Guid, Amount: decimal }
- Validation: AccountId required; Amount > 0.
- Behavior: Checks sufficient balance; deducts amount; records TransactionRecord (Withdrawal).

### 3. POST /api/accounts/transfer
- Request: { SourceAccountId: Guid, TargetAccountId: Guid, Amount: decimal }
- Validation: SourceAccountId != TargetAccountId; Amount > 0.
- Behavior: Executes withdrawal from source and deposit to target within a single ACID SQL transaction; records TransferOut and TransferIn ledger entries.

### 4. GET /api/accounts/overview
- Response: List of accounts with current balances and their 10 most recent ledger entries.

## **7. Quality & Acceptance Criteria**
1. Architecture Separation: Feature logic resides exclusively inside its respective slice under Features/.
2. Zero Code Duplication: Contracts and Request/Response DTOs are shared between ATM.Api and ATM.Client via ATM.Contracts.
3. Robust Error Handling: All domain exceptions (e.g., InsufficientFundsException) map to RFC 7807 responses (HTTP 400 Bad Request).
4. Data Consistency: Negative balances are impossible under concurrent load or network failure.