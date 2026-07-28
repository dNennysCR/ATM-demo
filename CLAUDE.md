# ATM Demo - Claude Code Guide

**Project**: Web-Based ATM Application  
**Framework**: .NET 10 / C# 13 + Blazor WASM  
**Architecture**: Vertical Slice Architecture (REPR Pattern)  
**Last Updated**: 2026-07-27  
**Spec Reference**: [refined-spec.md](./initial-definitions/refined-spec.md)

---

## Quick Start

### Prerequisites
- .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0
- Visual Studio 2022 (v17.10+) or VS Code with C# extensions

### Run Locally
```bash
cd src/ATM.Api
dotnet run
# Frontend auto-runs via Blazor WASM (https://localhost:5001)
```

### Project Structure
```
src/
├── ATM.Contracts/          Shared DTOs & error codes (used by both API & Blazor)
├── ATM.Api/                Backend API (FastEndpoints + EF Core)
│   ├── Features/           Vertical slices (Deposit, Withdraw, Transfer, GetOverview)
│   ├── Infrastructure/     Idempotency cache, exception middleware
│   └── Program.cs
└── ATM.Client/             Blazor WASM frontend
    ├── Pages/
    ├── Components/
    └── Services/           ApiClient, IdempotencyService, NotificationService
```

---

## Non-Negotiable Rules

1. **Spec Compliance**: Only implement features in [refined-spec.md](./initial-definitions/refined-spec.md). No scope creep or over-engineering.
2. **Architecture**: Vertical Slice Architecture strictly enforced. Feature logic stays in Features/{FeatureName}/.
3. **No External Packages**: Do not add NuGet or npm dependencies. Request approval first.
4. **In-Memory SQLite Only**: `DataSource=:memory:` connection string. No SQL Server, Postgres, or file-based persistence in phase 1.
5. **Shared Contracts**: All Request/Response DTOs live in ATM.Contracts; both API and Blazor consume them directly.
6. **Decimal Precision**: All monetary amounts use .NET `decimal` type (128-bit). Database: `DECIMAL(18, 2)`. Validation: reject > 2 decimal places.
7. **Idempotency Required**: All mutation endpoints (POST /deposit, /withdraw, /transfer) MUST support `X-Idempotency-Key` header.
8. **Optimistic Locking**: Account updates use EF Core `IsRowVersion()` to prevent race conditions. Return HTTP 409 on conflict.
9. **Error Format**: RFC 7807 (ProblemDetails) for all API errors.
10. **Transactional Integrity**: Multi-step operations (Transfer) wrapped in explicit EF Core transactions.

---

## C# Coding Standards

### File Organization & Naming

**Namespace & Top-Level Statements**
```csharp
namespace ATM.Api.Features.Deposit;

using FastEndpoints;
using FluentValidation;
using ATM.Contracts;

public class DepositEndpoint : Endpoint<DepositRequest, DepositResponse>
{
    // One endpoint per file
}
```

**File Naming Convention**
- Endpoints: `{FeatureName}Endpoint.cs`
- Validators: `{FeatureName}Validator.cs`
- Handlers: `{FeatureName}Handler.cs` (if using domain logic layer)

**Folder Structure per Feature**
```
Features/
├── Deposit/
│   ├── DepositEndpoint.cs
│   └── DepositValidator.cs
├── Withdraw/
├── Transfer/
└── GetOverview/
```

---

### Naming Conventions

| Element | Convention | Example |
|---------|-----------|---------|
| Namespaces | PascalCase, hierarchical | `ATM.Api.Features.Deposit` |
| Classes | PascalCase | `DepositEndpoint`, `Account`, `TransactionRecord` |
| Interfaces | PascalCase, prefix `I` | `IIdempotencyCache` |
| Private Fields | camelCase, prefix `_` | `_dbContext`, `_cache` |
| Constants | UPPER_SNAKE_CASE | `MAX_TRANSACTION_AMOUNT` |
| Request/Response DTOs | Suffix `Request`/`Response` | `DepositRequest`, `DepositResponse` |

---

### FastEndpoints Endpoint Pattern

```csharp
public class DepositEndpoint : Endpoint<DepositRequest, DepositResponse>
{
    private readonly AppDbContext _dbContext;

    public override void Configure()
    {
        Post("/api/accounts/deposit");
        AllowAnonymous();
        Validator<DepositValidator>();
    }

    public override async Task HandleAsync(DepositRequest req, CancellationToken ct)
    {
        var account = await _dbContext.Accounts
            .FirstOrDefaultAsync(a => a.Id == req.AccountId, ct);
        
        if (account is null)
            ThrowError(r => r.WithStatusCode(404).WithDetail("Account not found"));

        using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);
        try
        {
            account.Deposit(req.Amount);
            var record = TransactionRecord.Create(
                account.Id, TransactionType.Deposit, req.Amount, "Deposit");

            _dbContext.Accounts.Update(account);
            _dbContext.TransactionRecords.Add(record);
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await SendOkAsync(new DepositResponse(
                account.Id, account.AccountNumber, account.Balance, record.Id),
                cancellation: ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            ThrowError(r => r.WithStatusCode(409)
                .WithDetail("Account was modified. Please retry."));
        }
    }
}
```

---

### Validation Pattern

```csharp
public class DepositValidator : Validator<DepositRequest>
{
    public DepositValidator()
    {
        RuleFor(x => x.AccountId)
            .NotEmpty().WithMessage("AccountId is required");

        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("Amount must be > $0.00")
            .Must(IsValidDecimalPlaces).WithMessage("Max 2 decimal places");
    }

    private static bool IsValidDecimalPlaces(decimal value)
    {
        var places = BitConverter.GetBytes(decimal.GetBits(value)[3])[2];
        return places <= 2;
    }
}
```

---

### Null-Safety & Modern C# Patterns

```csharp
// ✓ Use is null / is not null
if (account is null)
    return;

// ✓ Switch expressions
var message = status switch
{
    409 => "Conflict",
    404 => "Not Found",
    _ => "Unknown"
};

// ✓ Pattern matching
if (account is { Balance: > 0, AccountType: AccountType.Checking })
{
    // Process
}
```

---

### Async/Await Best Practices

```csharp
// ✓ Always use async for I/O
public async Task<Account?> GetAccountAsync(Guid id, CancellationToken ct)
{
    return await _dbContext.Accounts
        .FirstOrDefaultAsync(a => a.Id == id, ct);
}

// ✓ Pass CancellationToken through the chain
public override async Task HandleAsync(DepositRequest req, CancellationToken ct)
{
    var account = await GetAccountAsync(req.AccountId, ct);
}

// ✗ NEVER: .Result, .Wait(), blocking calls
```

---

## Domain Model

### Account (Aggregate Root)

```csharp
public class Account
{
    public Guid Id { get; private set; }
    public AccountType AccountType { get; private set; }
    public string AccountNumber { get; private set; } = string.Empty;
    public decimal Balance { get; private set; }
    public byte[]? RowVersion { get; set; } // Optimistic locking

    public void Deposit(decimal amount)
    {
        if (amount <= 0)
            throw new DomainException("Amount must be > $0.00");
        Balance += amount;
    }

    public void Withdraw(decimal amount)
    {
        if (amount <= 0)
            throw new DomainException("Amount must be > $0.00");
        if (Balance < amount)
            throw new InsufficientFundsException("Insufficient funds");
        Balance -= amount;
    }
}

public enum AccountType
{
    Checking = 1,
    Savings = 2
}
```

### TransactionRecord (Immutable Ledger)

```csharp
public class TransactionRecord
{
    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }
    public TransactionType Type { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset TimestampUtc { get; private set; }

    private TransactionRecord() { }

    public static TransactionRecord Create(
        Guid accountId, TransactionType type, decimal amount, string description)
    {
        return new TransactionRecord
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Type = type,
            Amount = amount,
            TimestampUtc = DateTimeOffset.UtcNow
        };
    }
}

public enum TransactionType
{
    Deposit = 1,
    Withdrawal = 2,
    TransferIn = 3,
    TransferOut = 4
}
```

---

## Database & EF Core

### AppDbContext

```csharp
public class AppDbContext : DbContext
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<TransactionRecord> TransactionRecords => Set<TransactionRecord>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Balance).HasColumnType("DECIMAL(18,2)");
            entity.Property(e => e.RowVersion).IsRowVersion();
            entity.HasIndex(e => e.AccountNumber).IsUnique();
        });

        modelBuilder.Entity<TransactionRecord>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Amount).HasColumnType("DECIMAL(18,2)");
        });
    }
}
```

### Seeding

```csharp
public static class DbSeeder
{
    public static async Task SeedInitialDataAsync(
        this AppDbContext context, CancellationToken ct = default)
    {
        if (await context.Accounts.AnyAsync(ct))
            return;

        context.Accounts.AddRange(
            Account.Create(AccountType.Checking, "ACC-00001", 1000.00m),
            Account.Create(AccountType.Savings, "ACC-00002", 5000.00m));

        await context.SaveChangesAsync(ct);
    }
}
```

---

## Idempotency & Concurrency

### Idempotency Middleware

```csharp
public interface IIdempotencyCache
{
    void Set(string key, (int StatusCode, object Body) response);
    (int StatusCode, object Body)? Get(string key);
}

public class InMemoryIdempotencyCache : IIdempotencyCache
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = 10000 });
    private const int ExpirationMinutes = 60;

    public void Set(string key, (int StatusCode, object Body) response)
    {
        var options = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(ExpirationMinutes))
            .SetSize(1);
        _cache.Set(key, response, options);
    }

    public (int StatusCode, object Body)? Get(string key) =>
        _cache.TryGetValue(key, out (int, object)? value) ? value : null;
}
```

### Optimistic Locking

```csharp
try
{
    account.Deposit(req.Amount);
    await _dbContext.SaveChangesAsync(ct);
}
catch (DbUpdateConcurrencyException)
{
    ThrowError(r => r.WithStatusCode(409)
        .WithDetail("Account was modified. Please retry."));
}
```

---

## Blazor Frontend

### API Client

```csharp
public class AtmApiClient
{
    private readonly HttpClient _httpClient;

    public async Task<DepositResponse> DepositAsync(
        DepositRequest request, CancellationToken ct = default)
    {
        var idempotencyKey = Guid.NewGuid().ToString();
        var msg = new HttpRequestMessage(HttpMethod.Post, "/api/accounts/deposit")
        {
            Content = JsonContent.Create(request)
        };
        msg.Headers.Add("X-Idempotency-Key", idempotencyKey);

        var response = await _httpClient.SendAsync(msg, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsAsync<DepositResponse>();
    }
}
```

### Blazor Component

```razor
@page "/deposit"
@inject AtmApiClient ApiClient
@inject NotificationService Notification

<div class="modal">
    <h3>Deposit Funds</h3>
    <input type="number" @bind="Amount" step="0.01" min="0.01" />
    <button @onclick="OnSubmit" disabled="@IsLoading">
        @(IsLoading ? "Processing..." : "Deposit")
    </button>
</div>

@code {
    decimal Amount;
    bool IsLoading;

    private async Task OnSubmit()
    {
        IsLoading = true;
        try
        {
            var response = await ApiClient.DepositAsync(
                new DepositRequest(AccountId, Amount));
            Notification.Success($"Deposited ${Amount}");
        }
        catch
        {
            Notification.Error("Deposit failed");
        }
        finally
        {
            IsLoading = false;
        }
    }
}
```

---

## Shared Contracts (ATM.Contracts)

```csharp
namespace ATM.Contracts;

public record DepositRequest(Guid AccountId, decimal Amount);
public record DepositResponse(Guid AccountId, string AccountNumber, decimal NewBalance, Guid TransactionId);

public record WithdrawRequest(Guid AccountId, decimal Amount);
public record TransferRequest(Guid SourceAccountId, Guid TargetAccountId, decimal Amount);

public record AccountOverviewResponse(AccountDto[] Accounts);
public record AccountDto(Guid Id, string AccountType, string AccountNumber, decimal Balance, TransactionDto[] Transactions);
public record TransactionDto(Guid Id, string Type, decimal Amount, DateTimeOffset TimestampUtc);
```

---

## Development Checklist

Before committing:
- [ ] Code follows naming conventions
- [ ] Validation in FastEndpoints.Configure()
- [ ] Domain rules in entity methods
- [ ] Transactions for multi-entity updates
- [ ] Error responses use ProblemDetails (RFC 7807)
- [ ] Idempotency key supported for mutations
- [ ] CancellationToken passed through async chains
- [ ] No .Result, .Wait(), or blocking calls
- [ ] Decimal amounts validated to max 2 places

---

## References

- [Refined Specification](./initial-definitions/refined-spec.md)
- [Tech Stack Overview](./initial-definitions/tech-stack.md)
- [FastEndpoints Docs](https://fast-endpoints.com)
- [EF Core Docs](https://learn.microsoft.com/en-us/ef/core/)
- [RFC 7807 Problem Details](https://tools.ietf.org/html/rfc7807)

---

## Key Differences from Initial Spec

See [refined-spec.md](./initial-definitions/refined-spec.md) for comprehensive details on all enhancements, error codes, frontend structure, CORS configuration, and concurrency retry logic.
