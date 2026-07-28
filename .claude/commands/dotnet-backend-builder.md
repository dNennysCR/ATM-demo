---
description: "Create or modify .NET 10 backend endpoints, services, and EF Core logic using FastEndpoints (REPR pattern) and vertical slice architecture. Use when implementing or extending ATM Demo backend features."
name: "dotnet-backend-builder"
---

# C# .NET 10 Backend Builder Guide (ATM Demo)

## Related Skills
- **Testing Patterns:** Refer to `.claude/instructions/testing-patterns.md`
- **Backend Patterns:** Refer to `.claude/instructions/backend-development-patterns.md`

---

## Before Starting
1. Identify the feature: Deposit, Withdraw, Transfer, or Balance inquiry
2. Check `src/Features/{FeatureName}/` folder structure
3. Review `AppDbContext.cs` for Account and Ledger entities
4. Understand idempotency protection (X-Idempotency-Key header)
5. Understand concurrency locking (RowVersion/Timestamp)
6. Understand audit trail (Ledger is append-only)

---

## Step-by-Step Instructions

### Step 0: Vertical Slice Architecture (VSA) + REPR Pattern

Each feature is self-contained:
```
Features/Deposit/
├── DepositEndpoint.cs           # FastEndpoints: Request → Response
├── DepositRequest.cs             # Input DTO
├── DepositValidator.cs           # FluentValidation rules
├── DepositResponse.cs            # Output DTO
├── IDepositService.cs            # Service interface
└── DepositService.cs             # Business logic implementation
```

**Naming Convention:**
- Endpoint: `DepositEndpoint` (extends `Endpoint<TRequest, TResponse>`)
- Request: `DepositRequest`
- Validator: `DepositValidator`
- Service Interface: `IDepositService`
- Service Implementation: `DepositService`

---

## Step 1: Define Request & Validator

Create `DepositRequest.cs` and `DepositValidator.cs`:

```csharp
namespace AtmDemo.Features.Deposit;

using System.ComponentModel.DataAnnotations;

public class DepositRequest
{
    [Required]
    public Guid AccountId { get; set; }

    [Required]
    [Range(0.01, 100000, ErrorMessage = "Amount must be between 0.01 and 100,000")]
    public decimal Amount { get; set; }
}
```

```csharp
namespace AtmDemo.Features.Deposit;

using FluentValidation;

public class DepositValidator : Validator<DepositRequest>
{
    public DepositValidator()
    {
        RuleFor(x => x.AccountId)
            .NotEmpty().WithMessage("AccountId is required");

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be greater than 0")
            .LessThanOrEqualTo(100000).WithMessage("Amount cannot exceed 100,000");
    }
}
```

---

## Step 2: Define Response DTO

Create `DepositResponse.cs`:

```csharp
namespace AtmDemo.Features.Deposit;

public class DepositResponse
{
    public bool Success { get; set; }
    public decimal NewBalance { get; set; }
    public string? Error { get; set; }
}
```

---

## Step 3: Create Service Interface & Implementation

Create `IDepositService.cs`:

```csharp
namespace AtmDemo.Features.Deposit;

public interface IDepositService
{
    Task<DepositResponse> DepositAsync(
        Guid accountId,
        decimal amount,
        string? idempotencyKey,
        CancellationToken ct);
}
```

Create `DepositService.cs`:

```csharp
namespace AtmDemo.Features.Deposit;

using Microsoft.EntityFrameworkCore;
using AtmDemo.Data;

public class DepositService : IDepositService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<DepositService> _logger;

    public DepositService(AppDbContext dbContext, ILogger<DepositService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<DepositResponse> DepositAsync(
        Guid accountId,
        decimal amount,
        string? idempotencyKey,
        CancellationToken ct)
    {
        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than 0", nameof(amount));

        // Check idempotency: Has this request already been processed?
        if (!string.IsNullOrEmpty(idempotencyKey))
        {
            var existingTransaction = await _dbContext.Ledger
                .FirstOrDefaultAsync(l => l.IdempotencyKey == idempotencyKey, ct);

            if (existingTransaction != null)
            {
                _logger.LogInformation("Idempotent request: {IdempotencyKey}", idempotencyKey);
                return new DepositResponse
                {
                    Success = true,
                    NewBalance = existingTransaction.AccountBalance
                };
            }
        }

        // Retrieve account
        var account = await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == accountId, ct);
        if (account == null)
            throw new InvalidOperationException($"Account {accountId} not found");

        try
        {
            // Update balance
            account.Balance += amount;

            // Create ledger entry (append-only)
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

            _logger.LogInformation(
                "Deposit successful. AccountId={AccountId}, Amount={Amount}, NewBalance={NewBalance}",
                accountId, amount, account.Balance);

            return new DepositResponse
            {
                Success = true,
                NewBalance = account.Balance
            };
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict on account {AccountId}", accountId);
            throw new InvalidOperationException("Account was modified by another request. Please retry.", ex);
        }
    }
}
```

---

## Step 4: Create FastEndpoints Endpoint

Create `DepositEndpoint.cs`:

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
            s.Description = "Add money to account with idempotency protection via X-Idempotency-Key header";
            s.ExampleRequest = new DepositRequest { AccountId = Guid.NewGuid(), Amount = 100m };
            s.ResponseExample(200, new DepositResponse { Success = true, NewBalance = 1100m });
        });
    }

    public override async Task HandleAsync(DepositRequest req, CancellationToken ct)
    {
        // Extract idempotency key from request header
        var idempotencyKey = HttpContext.Request.Headers["X-Idempotency-Key"].ToString();

        try
        {
            var response = await _service.DepositAsync(
                req.AccountId,
                req.Amount,
                idempotencyKey,
                ct
            );

            await SendOkAsync(response, cancellation: ct);
        }
        catch (InvalidOperationException ex)
        {
            await SendAsync(
                new DepositResponse { Success = false, Error = ex.Message },
                404,
                cancellation: ct
            );
        }
        catch (ArgumentException ex)
        {
            await SendAsync(
                new DepositResponse { Success = false, Error = ex.Message },
                400,
                cancellation: ct
            );
        }
    }
}
```

---

## Step 5: Register Service in Dependency Injection

In `Program.cs`:

```csharp
builder.Services
    .AddScoped<IDepositService, DepositService>()
    .AddScoped<IWithdrawService, WithdrawService>()
    .AddScoped<ITransferService, TransferService>()
    .AddScoped<IBalanceService, BalanceService>();
```

---

## Step 6: Database Context Setup

Review `AppDbContext.cs`:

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

Ensure `Program.cs` configures in-memory database:

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("AtmDemoDb")
);
```

---

## Step 7: Error Handling (Global Exception Middleware)

Configure in `Program.cs`:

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
                Details = "Account was modified. Please retry with a new idempotency key.",
                StatusCode = 409
            },
            InvalidOperationException when exception.Message.Contains("not found") => new ErrorResponse
            {
                Error = "Not found",
                Details = exception.Message,
                StatusCode = 404
            },
            ArgumentException => new ErrorResponse
            {
                Error = "Invalid argument",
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
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(response);
    });
});
```

---

## Key Patterns for ATM Demo

### Idempotency Protection
- **Purpose:** Ensure POST requests are executed exactly once
- **Implementation:** Check if `X-Idempotency-Key` exists in Ledger; if yes, return cached response
- **Critical:** All deposit/withdraw/transfer operations MUST check idempotency

### Concurrency Locking
- **Purpose:** Prevent race conditions during concurrent account updates
- **Implementation:** Account entity has `[Timestamp] byte[] RowVersion`
- **Handling:** Catch `DbUpdateConcurrencyException` and instruct client to retry

### Audit Trail (Ledger)
- **Purpose:** Maintain immutable transaction history
- **Implementation:** Every transaction creates a LedgerEntry; entries are never updated/deleted
- **Benefits:** Complete audit trail, compliance, dispute resolution

---

## Do Not

**CRITICAL:**
- ❌ Do NOT use `Update-Database` or migrations — in-memory database only, schema defined in `OnModelCreating()`
- ❌ Do NOT hardcode timeouts, connection strings, or API URLs — use configuration
- ❌ Do NOT skip idempotency checks on state-changing operations
- ❌ Do NOT catch `DbUpdateConcurrencyException` silently — propagate to client as 409 Conflict
- ❌ Do NOT modify ledger entries after creation — ledger is append-only
- ❌ Do NOT use `.Result` or `.Wait()` on async calls — always use `await`
- ❌ Do NOT log sensitive data (account numbers, balances) — be mindful of what you log

---

## Example Workflow: Creating Withdraw Endpoint

1. **Create DTOs** – `WithdrawRequest.cs`, `WithdrawResponse.cs`, `WithdrawValidator.cs`
2. **Create Service** – `IWithdrawService.cs`, `WithdrawService.cs`
   - Check idempotency key first
   - Validate sufficient balance
   - Update account balance
   - Create ledger entry
   - Handle concurrency exceptions
3. **Create Endpoint** – `WithdrawEndpoint.cs`
   - Extract X-Idempotency-Key from headers
   - Call service
   - Return response with appropriate status code
4. **Register in DI** – Add to `Program.cs`
5. **Test**
   - Service tests: happy path, insufficient funds, idempotency, concurrency
   - Endpoint tests: 200 OK, 400 Bad Request, 409 Conflict, 404 Not Found
   - See `.claude/instructions/testing-patterns.md`
