---
description: "Use when: implementing backend API endpoints, services, and EF Core logic in the ATM Demo. Enforces conventions for FastEndpoints (REPR pattern), vertical slice architecture, idempotency protection, concurrency locking, and audit trails."
globs: "src/**/*.cs"
---

# ATM Demo Backend Development Patterns

This document establishes backend-specific coding conventions and architectural patterns for the ATM Demo.

## 1. Architecture Overview

### 1.1 Vertical Slice Architecture (VSA) + REPR Pattern
- Each feature (Deposit, Withdraw, Transfer, Balance) is self-contained
- One endpoint per feature file
- Request/Response DTOs co-located with endpoint
- FastEndpoints handles HTTP routing, validation, and response mapping

Structure:
```
Features/
├── Deposit/
│   ├── DepositEndpoint.cs      # FastEndpoints: Request → Response
│   ├── DepositRequest.cs        # Input DTO
│   ├── DepositValidator.cs      # FluentValidation rules
│   └── DepositResponse.cs       # Output DTO
├── Withdraw/
├── Transfer/
└── Balance/
```

### 1.2 Domain Model + Ledger Pattern
- `Account` entity encapsulates balance logic
- `Ledger` entity maintains immutable append-only transaction history
- Both entities use EF Core with SQLite In-Memory database

## 2. FastEndpoints Endpoint Implementation

### 2.1 Endpoint Structure
Create endpoint extending `Endpoint<TRequest, TResponse>`:

```csharp
namespace AtmDemo.Features.Deposit;

using FastEndpoints;

public class DepositEndpoint : Endpoint<DepositRequest, DepositResponse>
{
    private readonly IDepositService _service;

    public DepositEndpoint(IDepositService service) => _service = service;

    public override void Configure()
    {
        Post("/api/accounts/{AccountId}/deposit");
        AllowAnonymous();
        Validator<DepositValidator>();
        Summary(s =>
        {
            s.Summary = "Deposit funds into account";
            s.Description = "Add money to account with idempotency protection";
            s.ExampleRequest = new DepositRequest { AccountId = Guid.NewGuid(), Amount = 100m };
            s.ResponseExample(200, new DepositResponse { Success = true, NewBalance = 1100m });
        });
    }

    public override async Task HandleAsync(DepositRequest req, CancellationToken ct)
    {
        // Extract idempotency key from header
        var idempotencyKey = HttpContext.Request.Headers["X-Idempotency-Key"].ToString();
        
        var response = await _service.DepositAsync(
            req.AccountId,
            req.Amount,
            idempotencyKey,
            ct
        );
        
        await SendOkAsync(response, cancellation: ct);
    }
}
```

### 2.2 Request/Response DTOs
- Request DTOs include validation attributes: [Required], [Range], [StringLength]
- Response DTOs are read-only
- Never expose domain models directly

```csharp
public class DepositRequest
{
    [Required]
    public Guid AccountId { get; set; }

    [Required]
    [Range(0.01, 100000, ErrorMessage = "Amount must be between 0.01 and 100000")]
    public decimal Amount { get; set; }
}

public class DepositResponse
{
    public bool Success { get; set; }
    public decimal NewBalance { get; set; }
    public string? Error { get; set; }
}
```

### 2.3 Validators (FluentValidation)
```csharp
public class DepositValidator : Validator<DepositRequest>
{
    public DepositValidator()
    {
        RuleFor(x => x.AccountId)
            .NotEmpty().WithMessage("AccountId is required");

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be greater than 0")
            .LessThanOrEqualTo(100000).WithMessage("Amount cannot exceed 100000");
    }
}
```

## 3. Idempotency Protection

### 3.1 X-Idempotency-Key Header
- Client must supply `X-Idempotency-Key` header for deposit/withdraw/transfer operations
- Idempotency key uniquely identifies the request
- Same key + same request = same response (no duplicate transaction)
- Implement at service layer, not endpoint

```csharp
public class DepositService : IDepositService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<DepositService> _logger;

    public async Task<DepositResponse> DepositAsync(
        Guid accountId,
        decimal amount,
        string? idempotencyKey,
        CancellationToken ct)
    {
        // Check if idempotency key was already processed
        if (!string.IsNullOrEmpty(idempotencyKey))
        {
            var existingTransaction = await _dbContext.Ledger
                .FirstOrDefaultAsync(l => l.IdempotencyKey == idempotencyKey, ct);

            if (existingTransaction != null)
            {
                // Return cached response
                return new DepositResponse
                {
                    Success = true,
                    NewBalance = existingTransaction.AccountBalance
                };
            }
        }

        // Process transaction (create new entry in Ledger)
        var account = await _dbContext.Accounts.FindAsync(new object[] { accountId }, cancellationToken: ct);
        if (account == null)
            throw new InvalidOperationException("Account not found");

        account.Balance += amount;

        var ledgerEntry = new LedgerEntry
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Type = TransactionType.Deposit,
            Amount = amount,
            AccountBalance = account.Balance,
            IdempotencyKey = idempotencyKey,
            Timestamp = DateTime.UtcNow
        };

        _dbContext.Ledger.Add(ledgerEntry);
        await _dbContext.SaveChangesAsync(ct);

        return new DepositResponse
        {
            Success = true,
            NewBalance = account.Balance
        };
    }
}
```

## 4. Concurrency Locking (Optimistic)

### 4.1 Row Version Token (RowVersion)
- All entities have `byte[] RowVersion` property (SQL Server timestamp)
- EF Core manages RowVersion automatically
- If concurrent update detected: throw `DbUpdateConcurrencyException`
- Client must retry with exponential backoff

```csharp
public class Account
{
    public Guid Id { get; set; }
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; }
    
    [Timestamp]
    public byte[] RowVersion { get; set; } = default!;
}
```

### 4.2 Handling Concurrency Exceptions
```csharp
try
{
    await _dbContext.SaveChangesAsync(ct);
}
catch (DbUpdateConcurrencyException ex)
{
    _logger.LogWarning("Concurrency conflict detected. Retrying...");
    throw new ConcurrencyException("Account was modified by another request. Please retry.");
}
```

## 5. Audit Trail (Ledger Pattern)

### 5.1 Immutable Ledger Design
- Every transaction creates an immutable ledger entry
- Ledger entries are append-only (never updated/deleted)
- Ledger records: transaction type, amount, resulting balance, timestamp, idempotency key

```csharp
public class LedgerEntry
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public TransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public decimal AccountBalance { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public enum TransactionType
{
    Deposit,
    Withdraw,
    Transfer
}
```

### 5.2 Querying Ledger
History endpoint returns paginated ledger entries:

```csharp
public class BalanceEndpoint : Endpoint<BalanceRequest, BalanceResponse>
{
    public override async Task HandleAsync(BalanceRequest req, CancellationToken ct)
    {
        var account = await _dbContext.Accounts.FindAsync(new object[] { req.AccountId }, cancellationToken: ct);
        var history = await _dbContext.Ledger
            .Where(l => l.AccountId == req.AccountId)
            .OrderByDescending(l => l.Timestamp)
            .Take(100)
            .ToListAsync(ct);

        await SendOkAsync(new BalanceResponse
        {
            Balance = account!.Balance,
            History = history.Select(h => new TransactionDto
            {
                Type = h.Type.ToString(),
                Amount = h.Amount,
                Timestamp = h.Timestamp
            }).ToList()
        }, cancellation: ct);
    }
}
```

## 6. Error Handling

### 6.1 Standard HTTP Status Codes
- **200 OK** – Transaction successful
- **400 Bad Request** – Validation error (amount <= 0, etc.)
- **404 Not Found** – Account not found
- **409 Conflict** – Concurrency exception or insufficient funds
- **422 Unprocessable Entity** – Business rule violation (overdraft protection)

### 6.2 Error Response Format
```csharp
public class ErrorResponse
{
    public string Error { get; set; } = string.Empty;
    public string? Details { get; set; }
    public int StatusCode { get; set; }
}
```

### 6.3 Exception Middleware
```csharp
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        
        var response = exception switch
        {
            DbUpdateConcurrencyException => new ErrorResponse
            {
                Error = "Concurrency conflict",
                Details = "Account was modified. Please retry.",
                StatusCode = 409
            },
            InvalidOperationException => new ErrorResponse
            {
                Error = "Invalid operation",
                Details = exception.Message,
                StatusCode = 400
            },
            _ => new ErrorResponse
            {
                Error = "Internal server error",
                StatusCode = 500
            }
        };

        context.Response.StatusCode = response.StatusCode;
        await context.Response.WriteAsJsonAsync(response);
    });
});
```

## 7. Service Layer

### 7.1 Service Interface & Implementation
- Always create interface before implementation
- Services contain all business logic
- Endpoints are thin request/response handlers
- Use dependency injection

```csharp
public interface IDepositService
{
    Task<DepositResponse> DepositAsync(Guid accountId, decimal amount, string? idempotencyKey, CancellationToken ct);
}

public class DepositService : IDepositService
{
    private readonly AppDbContext _dbContext;

    public DepositService(AppDbContext dbContext) => _dbContext = dbContext;

    public async Task<DepositResponse> DepositAsync(...)
    {
        // Implementation
    }
}
```

### 7.2 Dependency Injection (Program.cs)
```csharp
builder.Services
    .AddScoped<IDepositService, DepositService>()
    .AddScoped<IWithdrawService, WithdrawService>()
    .AddScoped<ITransferService, TransferService>()
    .AddScoped<IBalanceService, BalanceService>();
```

## 8. Database Configuration

### 8.1 EF Core In-Memory Setup
```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("AtmDemoDb")
);
```

### 8.2 DbContext Configuration
```csharp
public class AppDbContext : DbContext
{
    public DbSet<Account> Accounts { get; set; }
    public DbSet<LedgerEntry> Ledger { get; set; }

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Balance).HasPrecision(18, 2);
            entity.Property(e => e.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<LedgerEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Amount).HasPrecision(18, 2);
            entity.Property(e => e.AccountBalance).HasPrecision(18, 2);
            entity.HasIndex(e => e.IdempotencyKey).IsUnique();
        });
    }
}
```

## 9. Common Patterns to Avoid

❌ **Don't Do This:**
- Querying database in endpoints – Delegate to services
- Hardcoding business logic values – Use constants or configuration
- Missing idempotency keys on state-changing operations
- Not checking row versions for concurrent updates
- Exposing exception details to clients – Use centralized exception middleware
- Updating ledger entries – Ledger is append-only
- Missing validation on decimal amounts – Always validate in validator
- Not using async/await – All I/O operations must be async

## 10. Example Workflow: Creating Deposit Endpoint

1. **Define DTOs** (`DepositRequest.cs`, `DepositResponse.cs`)
2. **Create Validator** (`DepositValidator.cs`)
3. **Create Service Interface** (`IDepositService.cs`)
4. **Implement Service** (`DepositService.cs`) – Contains business logic, idempotency, concurrency handling
5. **Create Endpoint** (`DepositEndpoint.cs`) – Thin layer that calls service
6. **Register in DI** (Program.cs)
7. **Test** – Service tests: happy path, duplicates, concurrency; Endpoint tests: status codes, response format
