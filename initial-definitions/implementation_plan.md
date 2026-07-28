# ATM Demo - Implementation Plan

**Project**: Web-Based ATM Application  
**Framework**: .NET 10 / C# 13 + Blazor WASM  
**Architecture**: Vertical Slice Architecture (REPR Pattern)  
**Plan Created**: 2026-07-27  
**Reference Spec**: [refined-spec.md](./refined-spec.md)  
**Orchestration Methodology**: [general-orchestrator.md](../.claude/agents/general-orchestrator.md)

---

## Executive Summary

This plan decomposes the ATM Demo into **5 phases** with **28 tasks** organized by dependency. Phases 1-3 focus on backend infrastructure, domain models, and core endpoints. Phase 4 implements the Blazor frontend. Phase 5 validates integration and concurrency.

**Critical Constraints:**
- All monetary amounts must use `decimal` type with DECIMAL(18,2) database column
- Idempotency key (`X-Idempotency-Key` header) required for all mutations; requires **two-component architecture** (pre-processor for cache check, middleware for response caching)
- Optimistic locking via `long Version` concurrency token (NOT byte[] RowVersion; SQLite doesn't auto-increment byte arrays like SQL Server)
- In-memory SQLite via **singleton SqliteConnection** (opened at startup, held for app lifetime; ensures data persists across DbContext instances)
- FastEndpoints REPR pattern (one endpoint per file); **NO separate Handler.cs files** (Endpoint IS the handler)
- Dual-project launch: both ATM.Api (5000) and ATM.Client (5001) via composite launchSettings profile
- All Request/Response DTOs in `ATM.Contracts` shared with Blazor

---

## Phase 1: Project Setup & Shared Infrastructure

**Goal**: Establish project structure, shared contracts, and database foundation.  
**Duration**: Est. 2-3 hours  
**Deliverables**: 3 projects created, initial contracts defined, database seeding logic.

### Task 1.1: Create Solution & Projects
**Area**: Backend / Project Structure  
**Acceptance Criteria**:
- Solution file (`ATM.sln`) created
- Three projects created: `ATM.Contracts`, `ATM.Api`, `ATM.Client`
- All projects target .NET 10
- Package references: FastEndpoints, FluentValidation, EF Core 10
- **Multi-project launch configuration**: Create `Properties/launchSettings.json` with composite profile to launch both `ATM.Api` (https://localhost:5000) and `ATM.Client` (https://localhost:5001) simultaneously

**Expected Evidence**:
- Solution builds without errors: `dotnet build`
- Both projects launch with single command: `dotnet run` or VS "Start" button
- Both ports (5000, 5001) listening
- All projects appear in VS Solution Explorer
- launchSettings.json with composite profile configured

**Dependencies**: None

---

### Task 1.2: Define Shared Contracts (ATM.Contracts)
**Area**: Backend / Shared Layer  
**Acceptance Criteria**:
- Dto records defined: `AccountDto`, `TransactionDto`
- Request records defined: `DepositRequest`, `WithdrawRequest`, `TransferRequest`
- Response records defined: `DepositResponse`, `WithdrawResponse`, `TransferResponse`, `AccountOverviewResponse`
- All DTOs use `decimal` for Amount/Balance
- Error code constants defined (VALIDATION_ERROR, INSUFFICIENT_FUNDS, CONCURRENCY_CONFLICT, etc.)
- All classes in namespace `ATM.Contracts`

**Expected Evidence**:
- `ATM.Contracts/Dtos/` folder contains 8 DTO files
- `ATM.Contracts/Constants/ErrorCodes.cs` exists with all error codes
- Solution builds; no compilation errors in contracts

**Dependencies**: Task 1.1

---

### Task 1.3: Configure EF Core Database Context & Singleton Connection
**Area**: Backend / Data Layer  
**Acceptance Criteria**:
- `AppDbContext` created with DbSet<Account> and DbSet<TransactionRecord>
- **CRITICAL**: Use a single `SqliteConnection` instance (opened at startup, held for app lifetime) instead of `DataSource=:memory:`
  - Create static `SqliteConnection` in Program.cs with connection string `"DataSource=:memory:"`
  - Open connection in `Program.cs` before building the app
  - Pass connection instance to DbContext via `DbContextOptions.UseSqlite(connection)`
- Account entity mapping configured with concurrency token (see Task 1.4)
- TransactionRecord entity mapping configured as immutable
- DECIMAL(18,2) column type enforced for Balance and Amount
- Unique constraint on Account.AccountNumber
- OnModelCreating override implemented

**Expected Evidence**:
- `ATM.Api/Features/Accounts/AppDbContext.cs` created
- `ATM.Api.csproj` includes EF Core SQLite references
- `Program.cs` instantiates and opens `SqliteConnection` at startup
- DbContext accepts connection instance in constructor
- Data persists across DbContext instances (same connection)
- In-memory database initialization succeeds in code

**Dependencies**: Task 1.2

---

### Task 1.4: Create Domain Models (Account & TransactionRecord)
**Area**: Backend / Domain Layer  
**Acceptance Criteria**:
- `Account` class created as aggregate root with:
  - Id, AccountType, AccountNumber, Balance properties (private setters)
  - **Concurrency token**: Use `long Version { get; set; }` (NOT byte[] RowVersion)
    - SQLite requires manual increment on update via EF Core shadow property or explicit logic
    - Configure in OnModelCreating with `.Property(a => a.Version).IsConcurrencyToken()`
  - Deposit(decimal amount) domain method
  - Withdraw(decimal amount) domain method with insufficient funds check
  - Static Create factory method
- `TransactionRecord` class created as immutable with:
  - Id, AccountId, Type, Amount, Description, SourceAccountId, TargetAccountId, TimestampUtc
  - Private constructor; only static Create factory
- `AccountType` enum: Checking = 1, Savings = 2
- `TransactionType` enum: Deposit = 1, Withdrawal = 2, TransferIn = 3, TransferOut = 4
- All monetary properties use `decimal`

**Expected Evidence**:
- `ATM.Api/Features/Accounts/Account.cs` created with domain logic and `long Version` property
- `ATM.Api/Features/Accounts/TransactionRecord.cs` created as immutable
- Domain methods enforce invariants (amount > 0, balance >= withdrawal amount)
- Code compiles; domain logic validates with unit tests (Phase 5)

**Dependencies**: Task 1.2, 1.3

---

### Task 1.5: Implement Database Seeding
**Area**: Backend / Database  
**Acceptance Criteria**:
- `DbSeeder` static class created with `SeedInitialDataAsync()` method
- Idempotent: only seeds if Accounts table is empty
- Creates two default accounts:
  - Checking: AccountNumber = "ACC-00001", Balance = $1,000.00
  - Savings: AccountNumber = "ACC-00002", Balance = $5,000.00
- Seeding called in Program.cs on application startup
- No duplicate accounts created on repeated runs

**Expected Evidence**:
- `ATM.Api/Features/Accounts/DbSeeder.cs` created
- Program.cs includes seeding call
- Application starts; seeding completes without errors
- Database query confirms two accounts exist after startup

**Dependencies**: Task 1.4

---

### Task 1.6: Configure Program.cs & Middleware
**Area**: Backend / Infrastructure  
**Acceptance Criteria**:
- **Singleton SqliteConnection** (Task 1.3):
  - Instantiate `SqliteConnection` with `"DataSource=:memory:"` at top of Program.cs
  - Call `.Open()` immediately after instantiation
  - Pass connection instance to DbContext factory
- FastEndpoints configured with `builder.AddFastEndpoints()`
- EF Core configured with singleton connection: `options.UseSqlite(sqliteConnection)`
- DbContext registered with correct connection lifetime
- FluentValidation auto-wired into FastEndpoints
- CORS configured for Blazor frontend origin (https://localhost:5001)
- Global exception middleware registered for ProblemDetails (RFC 7807)
- Idempotency cache service registered (Phase 2)
- Application maps FastEndpoints routes

**Expected Evidence**:
- `Program.cs` fully configured with singleton connection
- No unhandled exception warnings
- `dotnet run` starts server on https://localhost:5000
- Data persists across requests (same SqliteConnection held throughout app lifetime)
- CORS headers present for Blazor requests

**Dependencies**: Task 1.2, 1.3, 1.5

---

## Phase 2: Idempotency & Concurrency Infrastructure

**Goal**: Implement idempotency protection and optimistic locking middleware.  
**Duration**: Est. 1-2 hours  
**Deliverables**: Idempotency cache, concurrency exception handling.

### Task 2.1: Implement Idempotency Cache Interface & In-Memory Implementation
**Area**: Backend / Infrastructure  
**Acceptance Criteria**:
- `IIdempotencyCache` interface defined with `Set(key, response)` and `Get(key)` methods
- `InMemoryIdempotencyCache` implemented using MemoryCache
- TTL: 1 hour (configurable via appsettings)
- Max entries: 10,000 with LRU eviction
- Thread-safe operations
- Registered as singleton in DI container

**Expected Evidence**:
- `ATM.Api/Infrastructure/Idempotency/IdempotencyCache.cs` created
- `ATM.Api/Infrastructure/Idempotency/IIdempotencyCache.cs` interface defined
- Code includes memory pressure handling
- DI registration in Program.cs

**Dependencies**: Task 1.6

---

### Task 2.2: Implement Idempotency Pre-Processor & Response Caching Middleware
**Area**: Backend / Infrastructure  
**Acceptance Criteria**:
- **Two coordinated components** (FastEndpoints pre-processor runs BEFORE endpoint; cannot capture response AFTER):

**2.2a - IdempotencyPreProcessor** (Pre-request hook):
- FastEndpoints PreProcessor checks `X-Idempotency-Key` header on POST requests
- If key exists in cache: retrieve cached response & short-circuit (write cached status/body directly to response stream)
- If key is new: allow request to proceed to endpoint handler
- Validation error if idempotency key missing on mutation request
- Applies only to POST endpoints (Deposit, Withdraw, Transfer)

**2.2b - IdempotencyResponseMiddleware** (Post-response hook):
- Middleware runs AFTER endpoint completes and response is ready to send
- Captures HTTP status code and serialized response body
- If request had valid `X-Idempotency-Key`, stores (statusCode, body) in IIdempotencyCache
- Allows response to flow normally to client
- Ensures subsequent requests with same key get identical cached response

**Expected Evidence**:
- `ATM.Api/Infrastructure/Idempotency/IdempotencyPreProcessor.cs` created (checks cache, short-circuits on hit)
- `ATM.Api/Infrastructure/Idempotency/IdempotencyResponseMiddleware.cs` created (captures & caches response)
- Both components registered in Program.cs
- Pre-processor registered in FastEndpoints
- Middleware registered in middleware pipeline (BEFORE response sends)
- Manual test: POST with idempotency key → response cached → retry with same key returns identical cached response
- Database confirms only one transaction created (no duplicates)

**Dependencies**: Task 2.1

---

### Task 2.3: Configure Optimistic Locking Exception Handler
**Area**: Backend / Infrastructure  
**Acceptance Criteria**:
- Global exception handler catches `DbUpdateConcurrencyException`
- Returns HTTP 409 (Conflict) with ProblemDetails
- Error code: `CONCURRENCY_CONFLICT`
- Error detail: "Account was modified by another request. Please retry."
- Works for all Account mutations (Deposit, Withdraw, Transfer)

**Expected Evidence**:
- Exception handler middleware registered in Program.cs
- Manual concurrency test: two simultaneous requests return 409 on second

**Dependencies**: Task 1.6

---

## Phase 3: Backend API Endpoints (REPR Pattern)

**Goal**: Implement 4 core FastEndpoints following REPR pattern.  
**Duration**: Est. 4-5 hours  
**Deliverables**: 4 validated endpoints with transactions, validation, error handling.

### Task 3.1: Implement Deposit Endpoint
**Area**: Backend / Endpoints  
**Acceptance Criteria**:
- Endpoint: `POST /api/accounts/deposit`
- Request: DepositRequest (AccountId, Amount)
- Validator: Amount > 0, max 2 decimal places, AccountId not empty
- Logic:
  - Load Account by AccountId
  - Call account.Deposit(amount) domain method
  - Create TransactionRecord with type=Deposit
  - Update Account, insert TransactionRecord in single transaction
  - Return DepositResponse with new balance and transaction ID
- Error handling:
  - 404 if account not found
  - 409 on concurrency failure (RowVersion mismatch)
  - 400 on validation failure
- Response: DepositResponse with AccountId, AccountNumber, NewBalance, TransactionId

**Expected Evidence**:
- `ATM.Api/Features/Deposit/DepositEndpoint.cs` created (all logic in one file; no separate Handler.cs)
- `ATM.Api/Features/Deposit/DepositValidator.cs` created
- Endpoint compiles; FastEndpoints route registered
- Manual test: POST with valid data returns 200 with response
- Manual test: POST with invalid AccountId returns 404
- Note: FastEndpoints Endpoint<TRequest, TResponse> IS the handler; execution logic stays in ExecuteAsync() override

**Dependencies**: Task 1.5, 2.2, 2.3

---

### Task 3.2: Implement Withdraw Endpoint
**Area**: Backend / Endpoints  
**Acceptance Criteria**:
- Endpoint: `POST /api/accounts/withdraw`
- Request: WithdrawRequest (AccountId, Amount)
- Validator: Amount > 0, max 2 decimal places, AccountId not empty
- Logic:
  - Load Account by AccountId
  - Call account.Withdraw(amount) domain method (throws if insufficient funds)
  - Create TransactionRecord with type=Withdrawal
  - Update Account, insert TransactionRecord in single transaction
  - Return WithdrawResponse with new balance
- Error handling:
  - 404 if account not found
  - 400 if insufficient funds (caught from domain exception)
  - 409 on concurrency failure
  - 400 on validation failure
- Response: WithdrawResponse

**Expected Evidence**:
- `ATM.Api/Features/Withdraw/WithdrawEndpoint.cs` created (all logic in one file; no separate Handler.cs)
- `ATM.Api/Features/Withdraw/WithdrawValidator.cs` created
- Endpoint compiles and routes correctly
- Manual test: Withdraw more than balance returns 400 with error code INSUFFICIENT_FUNDS
- Manual test: Valid withdrawal returns 200 with updated balance

**Dependencies**: Task 3.1

---

### Task 3.3: Implement Transfer Endpoint
**Area**: Backend / Endpoints  
**Acceptance Criteria**:
- Endpoint: `POST /api/accounts/transfer`
- Request: TransferRequest (SourceAccountId, TargetAccountId, Amount)
- Validator: Amount > 0, max 2 decimal places, SourceAccountId != TargetAccountId, both AccountIds required
- Logic:
  - Load source and target accounts
  - Wrap in explicit database transaction
  - Call source.Withdraw(amount) and target.Deposit(amount) domain methods
  - Create two TransactionRecords: TransferOut on source, TransferIn on target
  - Commit transaction on success; rollback on any failure
  - Return TransferResponse with both accounts' new balances
- Error handling:
  - 404 if source or target account not found
  - 400 if insufficient funds on source
  - 400 if SourceAccountId == TargetAccountId
  - 409 on concurrency failure (rollback partial changes)
  - 400 on validation failure
- Response: TransferResponse with sourceNewBalance, targetNewBalance

**Expected Evidence**:
- `ATM.Api/Features/Transfer/TransferEndpoint.cs` created (all logic in one file; no separate Handler.cs)
- Explicit transaction wrapping: `await dbContext.Database.BeginTransactionAsync()`
- Both domain methods called within transaction
- Two TransactionRecords created (TransferOut, TransferIn)
- Manual test: Valid transfer returns 200 with both balances updated
- Manual test: Transfer to same account returns 400 with error code SAME_ACCOUNT_TRANSFER

**Dependencies**: Task 3.2

---

### Task 3.4: Implement GetOverview Endpoint
**Area**: Backend / Endpoints  
**Acceptance Criteria**:
- Endpoint: `GET /api/accounts/overview`
- No request body
- Logic:
  - Load all accounts with their 10 most recent transactions (ordered by timestamp DESC)
  - Map to AccountOverviewResponse with AccountDto[] containing TransactionDto[] for each
- Response: AccountOverviewResponse with list of accounts and their transaction histories
- Error handling: 500 if database query fails

**Expected Evidence**:
- `ATM.Api/Features/GetOverview/GetOverviewEndpoint.cs` created
- No validator needed (GET request)
- Endpoint compiles and routes correctly
- Manual test: GET /api/accounts/overview returns 200 with all accounts and transactions
- Manual test: Transaction list limited to 10 most recent items per account

**Dependencies**: Task 3.1

---

## Phase 4: Blazor WebAssembly Frontend

**Goal**: Implement Blazor components, API client, and UI for account management.  
**Duration**: Est. 3-4 hours  
**Deliverables**: Responsive UI with forms, modals, transaction history.

### Task 4.1: Create API Client Service
**Area**: Frontend / Services  
**Acceptance Criteria**:
- `AtmApiClient` service created with methods:
  - `DepositAsync(DepositRequest, CancellationToken)`
  - `WithdrawAsync(WithdrawRequest, CancellationToken)`
  - `TransferAsync(TransferRequest, CancellationToken)`
  - `GetOverviewAsync(CancellationToken)`
- Each mutation method:
  - Generates UUID for `X-Idempotency-Key` header
  - Includes header in HTTP request
  - Returns strongly-typed response (from ATM.Contracts)
- Base URL configured from appsettings
- HttpClient injected from DI container
- Error responses parsed and thrown as HttpRequestException

**Expected Evidence**:
- `ATM.Client/Services/AtmApiClient.cs` created
- All methods are async and return correct types
- HttpClient configured with base URL and timeout
- IdempotencyService (Task 4.2) integrated for key generation
- No errors on compilation

**Dependencies**: Task 1.2, 1.6

---

### Task 4.2: Create Idempotency Service
**Area**: Frontend / Services  
**Acceptance Criteria**:
- `IdempotencyService` creates and caches UUID idempotency keys per action
- Methods:
  - `GenerateKey(): string` - returns new UUID
  - `GetKey(action: string): string` - retrieves or generates key for an action
  - `Clear(action: string)` - clears key after successful action
- Keys stored in session memory (in-memory dictionary)
- Keys auto-expire after 1 hour or on manual clear

**Expected Evidence**:
- `ATM.Client/Services/IdempotencyService.cs` created
- Service registered in Program.cs
- Generates valid GUIDs
- AtmApiClient uses this service for header generation

**Dependencies**: Task 4.1

---

### Task 4.3: Create Notification Service
**Area**: Frontend / Services  
**Acceptance Criteria**:
- `NotificationService` displays success/error toasts
- Methods:
  - `Success(message: string)` - show success toast (auto-dismiss 3 seconds)
  - `Error(message: string)` - show error toast (manual dismiss)
  - `Clear()` - clear all notifications
- Used by all form components for user feedback
- Integrates with main layout for toast rendering

**Expected Evidence**:
- `ATM.Client/Services/NotificationService.cs` created
- Service registered in DI container
- Toast component renders notifications from service
- No compilation errors

**Dependencies**: Task 4.1

---

### Task 4.4: Create Main Layout & Account Selector
**Area**: Frontend / Components  
**Acceptance Criteria**:
- `MainLayout.razor` created with:
  - Header with app title "ATM Application"
  - Account selector (Checking ↔ Savings dropdown/toggle)
  - Current balance display (prominent)
  - Toast notification area
  - @Body renderer for child pages
- `AccountSelector.razor` component:
  - Displays selected account type
  - Allows switching between Checking and Savings
  - Triggers page refresh on selection change
  - Emits account selection event to parent

**Expected Evidence**:
- `ATM.Client/MainLayout.razor` created
- `ATM.Client/Components/AccountSelector.razor` created
- No Blazor compilation errors
- Layout renders in browser without errors
- Account selector functional (clicking changes displayed account)

**Dependencies**: Task 4.1, 4.3

---

### Task 4.5: Create Account Overview Page & Transaction History
**Area**: Frontend / Pages  
**Acceptance Criteria**:
- `Index.razor` page:
  - Displays selected account overview (name, type, balance)
  - Shows balance prominently (large font)
  - Includes buttons: Deposit, Withdraw, Transfer
  - Renders transaction history component
- `TransactionHistory.razor` component:
  - Displays table with columns: Type, Amount, Description, Timestamp
  - Limited to 10 most recent transactions
  - Sorted by timestamp (newest first)
  - Shows "No transactions" if empty
  - Formatted currency display ($ notation)

**Expected Evidence**:
- `ATM.Client/Pages/Index.razor` created
- `ATM.Client/Components/TransactionHistory.razor` created
- Pages compile without Blazor errors
- Manual test: Page loads, displays account info and transactions
- Transaction table shows max 10 rows

**Dependencies**: Task 4.4

---

### Task 4.6: Create Deposit Modal
**Area**: Frontend / Components  
**Acceptance Criteria**:
- `DepositModal.razor` component:
  - Input field: Amount (decimal, min 0.01)
  - Button: "Deposit"
  - On submit:
    1. Validate amount (> 0.00, max 2 decimals)
    2. Generate idempotency key
    3. Call `ApiClient.DepositAsync()`
    4. On success: show success toast, refresh account overview, close modal
    5. On error: show error toast with error message
- Modal opens when "Deposit" button clicked on overview page
- Modal closes on success or manual close

**Expected Evidence**:
- `ATM.Client/Components/Modals/DepositModal.razor` created
- Form validation works (rejects amount <= 0)
- Manual test: Valid deposit shows success, updates balance
- Manual test: Invalid amount shows validation error
- Auto-retry on 409 concurrency error (up to 3x with backoff)

**Dependencies**: Task 4.1, 4.3, 4.5

---

### Task 4.7: Create Withdraw Modal
**Area**: Frontend / Components  
**Acceptance Criteria**:
- `WithdrawModal.razor` component:
  - Input field: Amount (decimal, min 0.01)
  - Button: "Withdraw"
  - Same flow as Deposit (validation, API call, toast, refresh)
  - On insufficient funds error: show specific error message
- Modal opens when "Withdraw" button clicked

**Expected Evidence**:
- `ATM.Client/Components/Modals/WithdrawModal.razor` created
- Form validation works
- Manual test: Valid withdrawal updates balance
- Manual test: Withdrawal exceeding balance shows 400 error with INSUFFICIENT_FUNDS code
- Auto-retry on 409 error

**Dependencies**: Task 4.6

---

### Task 4.8: Create Transfer Modal
**Area**: Frontend / Components  
**Acceptance Criteria**:
- `TransferModal.razor` component:
  - Input field: Amount (decimal, min 0.01)
  - Dropdown/selector: Target account (auto-populated with other account)
  - SourceAccountId: current selected account
  - Button: "Transfer"
  - Same flow as Deposit/Withdraw
  - On success: show success message with both balances updated
- Modal opens when "Transfer" button clicked

**Expected Evidence**:
- `ATM.Client/Components/Modals/TransferModal.razor` created
- Target account dropdown displays correctly
- Manual test: Valid transfer updates both accounts
- Manual test: Transfer to same account prevented (validation error)
- Auto-retry on 409 error

**Dependencies**: Task 4.7

---

## Phase 5: Integration Testing & Validation

**Goal**: Verify end-to-end functionality, concurrency handling, error cases.  
**Duration**: Est. 2-3 hours  
**Deliverables**: All acceptance criteria validated, edge cases confirmed.

### Task 5.1: Manual Integration Tests - Happy Path
**Area**: Testing / Integration  
**Acceptance Criteria**:
- Test Deposit:
  1. Start app, verify two accounts seeded
  2. Deposit $100 to Checking
  3. Verify balance updated: $1,100.00
  4. Verify transaction record created
  5. Get overview confirms new balance
- Test Withdraw:
  1. Withdraw $50 from Checking
  2. Verify balance: $1,050.00
  3. Verify transaction history shows withdrawal
- Test Transfer:
  1. Transfer $200 from Checking to Savings
  2. Verify Checking: $850.00
  3. Verify Savings: $5,200.00
  4. Verify both transaction records exist (TransferOut, TransferIn)

**Expected Evidence**:
- Curl commands or Postman tests with screenshots
- Database queries confirming balance and transaction updates
- Transaction history displays all operations in order

**Dependencies**: Task 4.8

---

### Task 5.2: Manual Integration Tests - Error Cases
**Area**: Testing / Integration  
**Acceptance Criteria**:
- Test Validation Errors:
  1. POST /api/accounts/deposit with amount = 0 → 400 VALIDATION_ERROR
  2. POST /api/accounts/deposit with amount = 100.505 (3 decimals) → 400 VALIDATION_ERROR
  3. POST /api/accounts/deposit with missing AccountId → 400 VALIDATION_ERROR
- Test Insufficient Funds:
  1. POST /api/accounts/withdraw with amount = $10,000 → 400 INSUFFICIENT_FUNDS
- Test Account Not Found:
  1. POST /api/accounts/deposit with invalid AccountId → 404 ACCOUNT_NOT_FOUND
- Test Same Account Transfer:
  1. POST /api/accounts/transfer with SourceAccountId == TargetAccountId → 400 SAME_ACCOUNT_TRANSFER

**Expected Evidence**:
- Curl/Postman tests for each error case
- Responses confirm correct error codes and HTTP status codes
- Error messages user-friendly

**Dependencies**: Task 5.1

---

### Task 5.3: Manual Idempotency Tests
**Area**: Testing / Idempotency  
**Acceptance Criteria**:
- Test Idempotency Key Caching:
  1. POST /api/accounts/deposit with X-Idempotency-Key: UUID-1
  2. Response: DepositResponse with balance $1,100.00
  3. Retry same request with same UUID-1 → same response (status 200, same balance)
  4. Verify only one transaction created (not two)
  5. Test with different key UUID-2 → new transaction created
- Test Missing Idempotency Key:
  1. POST /api/accounts/deposit without X-Idempotency-Key → 400 validation error

**Expected Evidence**:
- Curl tests with repeated requests using same/different X-Idempotency-Key values
- Database confirms single transaction (no duplicates)
- Response times consistent for cached responses

**Dependencies**: Task 5.2

---

### Task 5.4: Manual Concurrency Tests
**Area**: Testing / Concurrency  
**Acceptance Criteria**:
- Test Optimistic Locking:
  1. Load Account with RowVersion V1
  2. Thread A: Deposit $100 (RowVersion increments to V2)
  3. Thread B: Withdraw $50 using stale RowVersion V1 → 409 CONCURRENCY_CONFLICT
  4. Verify Account balance is $1,100.00 (only A's transaction applied)
  5. Verify no negative balance possible under concurrent load
- Test Concurrency with Idempotency:
  1. Send two concurrent requests with same X-Idempotency-Key
  2. First completes; second returns cached response
  3. Verify only one transaction created (idempotency wins)

**Expected Evidence**:
- Concurrent test script (PowerShell/bash with simultaneous curl requests)
- 409 response captured for stale RowVersion
- Balance remains consistent (no partial updates)
- Transaction count validates one operation per key

**Dependencies**: Task 5.3

---

### Task 5.5: Decimal Precision Tests
**Area**: Testing / Data Integrity  
**Acceptance Criteria**:
- Test Decimal Validation:
  1. Amount = 99.99 → accepted
  2. Amount = 99.999 → rejected (3 decimal places)
  3. Amount = 0.01 → accepted
  4. Amount = 0.001 → rejected
- Test Decimal Rounding (no rounding errors):
  1. Deposit $100.50
  2. Deposit $200.25
  3. Total = $300.75 (verify no floating-point errors)
  4. Database column DECIMAL(18,2) ensures precision

**Expected Evidence**:
- Validation tests reject 3+ decimal places
- Database queries confirm exact decimal values stored
- No floating-point precision errors in balance calculations

**Dependencies**: Task 5.4

---

### Task 5.6: Frontend Error Handling & Retry Logic
**Area**: Testing / Frontend  
**Acceptance Criteria**:
- Test Blazor Error Handling:
  1. Network error on API call → show error toast with message
  2. 400 error → show error toast with detail
  3. 404 error → show "Account not found" error
  4. 409 error → auto-retry up to 3 times with exponential backoff (100ms, 200ms, 400ms)
  5. Success on retry → show success toast
  6. Failure after 3 retries → show error message
- Test UI Responsiveness:
  1. Form disabled during API call (prevent double-submit)
  2. Loading indicator shown
  3. Re-enabled after response received

**Expected Evidence**:
- Manual tests in browser (open DevTools network tab)
- Simulate network delays; observe retry logic
- Multiple click attempts on button; only one request sent
- Error toasts appear for appropriate scenarios

**Dependencies**: Task 5.5

---

### Task 5.7: Final Build & Compilation Validation
**Area**: Testing / Build  
**Acceptance Criteria**:
- Backend build succeeds:
  - `dotnet build src/ATM.sln` → no errors or warnings
  - No obsolete API warnings
- Frontend Blazor compiles:
  - No RAZOR compilation errors
  - All components properly typed
- Dependencies:
  - No package version conflicts
  - All NuGet packages restore successfully

**Expected Evidence**:
- Build output: "Build succeeded."
- No compiler warnings or errors
- Solution builds in clean environment (`dotnet clean && dotnet build`)

**Dependencies**: Task 5.6

---

### Task 5.8: Final Acceptance Criteria Matrix
**Area**: Testing / Validation  
**Acceptance Criteria**:
- All 28 tasks completed and validated
- All endpoints respond with correct HTTP status codes
- All error scenarios handled with ProblemDetails
- Idempotency working end-to-end
- Concurrency protection in place (409 responses, no data loss)
- Decimal precision enforced throughout
- Blazor frontend responsive and error-tolerant
- Transaction integrity maintained (multi-step operations atomic)

**Expected Evidence**:
- Acceptance criteria matrix (see below) with all items PASS
- No blocked tasks
- No open defects

**Dependencies**: Task 5.7

---

## Acceptance Criteria Validation Matrix

| Task | Area | Acceptance Criterion | Implementation Status | Evidence | Status |
|:---|:---|:---|:---|:---|:---|
| 1.1 | Backend / Project | Solution & 3 projects created | ❌ Not Started | Solution builds | PENDING |
| 1.2 | Backend / Contracts | DTOs & error codes defined | ❌ Not Started | Compilation | PENDING |
| 1.3 | Backend / Data | EF Core DbContext configured | ❌ Not Started | Context compiles | PENDING |
| 1.4 | Backend / Domain | Account & TransactionRecord models | ❌ Not Started | Domain logic validates | PENDING |
| 1.5 | Backend / Database | Database seeding implemented | ❌ Not Started | Two accounts seeded on startup | PENDING |
| 1.6 | Backend / Infrastructure | Program.cs configured | ❌ Not Started | Server starts, routes mapped | PENDING |
| 2.1 | Backend / Infrastructure | Idempotency cache implemented | ❌ Not Started | Cache stores/retrieves responses | PENDING |
| 2.2 | Backend / Infrastructure | Idempotency pre-processor | ❌ Not Started | Header validation, caching works | PENDING |
| 2.3 | Backend / Infrastructure | Concurrency exception handler | ❌ Not Started | 409 response on RowVersion mismatch | PENDING |
| 3.1 | Backend / Endpoints | Deposit endpoint | ❌ Not Started | POST /deposit returns 200 with response | PENDING |
| 3.2 | Backend / Endpoints | Withdraw endpoint | ❌ Not Started | POST /withdraw returns 200; balance verified | PENDING |
| 3.3 | Backend / Endpoints | Transfer endpoint | ❌ Not Started | POST /transfer atomic; both balances updated | PENDING |
| 3.4 | Backend / Endpoints | GetOverview endpoint | ❌ Not Started | GET /overview returns accounts + transactions | PENDING |
| 4.1 | Frontend / Services | API client service | ❌ Not Started | All methods compile; calls succeed | PENDING |
| 4.2 | Frontend / Services | Idempotency service | ❌ Not Started | Generates & caches keys | PENDING |
| 4.3 | Frontend / Services | Notification service | ❌ Not Started | Toasts display success/error | PENDING |
| 4.4 | Frontend / Components | Main layout & account selector | ❌ Not Started | Layout renders; selector functional | PENDING |
| 4.5 | Frontend / Pages | Account overview & transaction history | ❌ Not Started | Page displays balances & recent transactions | PENDING |
| 4.6 | Frontend / Components | Deposit modal | ❌ Not Started | Modal opens, submits, shows success | PENDING |
| 4.7 | Frontend / Components | Withdraw modal | ❌ Not Started | Modal opens, submits, shows success | PENDING |
| 4.8 | Frontend / Components | Transfer modal | ❌ Not Started | Modal opens, submits, both balances updated | PENDING |
| 5.1 | Testing / Integration | Happy path tests | ❌ Not Started | Deposit, Withdraw, Transfer succeed | PENDING |
| 5.2 | Testing / Integration | Error case tests | ❌ Not Started | Validation, insufficient funds, 404 errors | PENDING |
| 5.3 | Testing / Integration | Idempotency tests | ❌ Not Started | Same key returns cached response; single transaction | PENDING |
| 5.4 | Testing / Integration | Concurrency tests | ❌ Not Started | 409 on stale RowVersion; no data corruption | PENDING |
| 5.5 | Testing / Integration | Decimal precision tests | ❌ Not Started | 3+ decimals rejected; no rounding errors | PENDING |
| 5.6 | Testing / Frontend | Frontend error handling | ❌ Not Started | Error toasts, retry logic, loading states | PENDING |
| 5.7 | Testing / Build | Build validation | ❌ Not Started | `dotnet build` succeeds | PENDING |
| 5.8 | Testing / Validation | Final acceptance matrix | ❌ Not Started | All items PASS | PENDING |

---

## Execution Guidelines

### Phase Sequencing
1. **Phase 1** must complete before Phases 2-3 (required infrastructure)
2. **Phase 2** and **Phase 3** can proceed in parallel (separate concerns)
3. **Phase 4** requires Phase 3 complete (API must exist)
4. **Phase 5** only after Phase 4 complete (integration testing)

### Parallel Execution Strategy
- **Backend (Phases 1-3)**: All tasks can proceed sequentially or with some parallelization after Task 1.2 (DTOs frozen)
- **Frontend (Phase 4)**: Can begin after Phase 1.6 (Program.cs configured) so API is available
- **Testing (Phase 5)**: Strictly sequential; depends on all prior phases

### Critical Dependency Points
- **Task 1.2 (Shared DTOs)**: Must be completed before any frontend or endpoint work
- **Task 1.5 (Seeding)**: Must verify database startup is stable
- **Task 3.1-3.3 (Core endpoints)**: Foundation for all frontend integration

### Validation Checkpoints
- After Phase 1: Verify solution builds, database initializes, accounts seeded
- After Phase 2: Verify idempotency cache works, concurrency exceptions caught
- After Phase 3: Verify all endpoints respond with correct data and errors
- After Phase 4: Verify Blazor components render, forms submit
- After Phase 5: Verify all acceptance criteria pass; no defects

---

## Risk & Mitigation

| Risk | Probability | Impact | Mitigation |
|:---|:---|:---|:---|
| Decimal precision issues (floating-point errors) | Medium | High | Enforce DECIMAL(18,2) in database; validate max 2 decimals in code |
| Concurrency race conditions (balance corruption) | Medium | Critical | Test extensively with concurrent requests; verify RowVersion increments |
| Idempotency key collisions | Low | Medium | Use UUID v4; verify cache eviction works |
| Blazor/FastEndpoints version incompatibilities | Low | High | Pin versions in `.csproj`; test early and often |
| Frontend/Backend contract mismatch | Medium | High | Freeze DTOs in Task 1.2; validate both sides use same contracts |

---

## Success Criteria (Final Validation)

✅ **All 28 tasks completed and passing**  
✅ **Solution builds without errors**  
✅ **All endpoints respond correctly (200, 400, 404, 409)**  
✅ **Idempotency end-to-end functional**  
✅ **Concurrency protection validated (409 responses)**  
✅ **Decimal precision enforced (no 3+ decimals accepted)**  
✅ **Transaction integrity verified (transfers atomic)**  
✅ **Blazor frontend responsive and error-tolerant**  
✅ **No data corruption or negative balances possible**  

---

## Orchestration Notes

This plan follows the general-orchestrator methodology:
- **Phase 1**: Executable planning (decomposed into 28 tasks)
- **Phase 2-4**: Delegation by specialty (backend, infrastructure, frontend)
- **Phase 5**: Iterative validation (manual testing, build validation)
- **Closure**: Final acceptance matrix with evidence

Each task includes:
- Area (backend, frontend, testing)
- Acceptance criteria (verifiable)
- Expected evidence (file, test, build output)
- Dependencies (sequencing)
