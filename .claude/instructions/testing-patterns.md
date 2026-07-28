---
description: "Use when: writing unit/integration tests for backend services, endpoints, and Blazor components. Enforces testing conventions for xUnit, Moq, and EF Core in-memory database."
globs: "tests/**/*(Tests.cs)"
---

# ATM Demo Testing Patterns & Guidelines

This document establishes testing conventions for the ATM Demo backend and frontend.

## 1. Backend Testing Patterns (xUnit + Moq + EF Core In-Memory)

### 1.1 Test Organization
- Test folder mirrors source structure: `src/Features/Deposit/` → `tests/Features/Deposit/`
- Test class naming: `{ClassName}Tests` (e.g., `DepositServiceTests`, `DepositEndpointTests`)
- Test method naming: `{Method}_{Condition}_{Expected}` (e.g., `DepositAsync_WithValidAmount_ReturnsSuccessResponse`)
- One logical behavior per test; never test multiple paths in one method

### 1.2 Service Layer Tests

#### Test Structure with In-Memory Database
```csharp
public class DepositServiceTests : IAsyncLifetime
{
    private AppDbContext _dbContext = null!;
    private DepositService _service = null!;
    private ILogger<DepositService> _logger = null!;

    public async Task InitializeAsync()
    {
        // Create fresh in-memory database for each test
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"AtmDb_{Guid.NewGuid()}")
            .Options;

        _dbContext = new AppDbContext(options);
        _logger = new Mock<ILogger<DepositService>>().Object;
        _service = new DepositService(_dbContext);

        // Seed test data
        var account = new Account { Id = Guid.NewGuid(), Balance = 1000m };
        _dbContext.Accounts.Add(account);
        await _dbContext.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
    }

    [Fact]
    public async Task DepositAsync_WithValidAmount_ReturnsSuccessResponse()
    {
        // Arrange
        var accountId = _dbContext.Accounts.First().Id;
        var request = new DepositRequest { AccountId = accountId, Amount = 100m };
        var idempotencyKey = Guid.NewGuid().ToString();

        // Act
        var response = await _service.DepositAsync(accountId, 100m, idempotencyKey, CancellationToken.None);

        // Assert
        Assert.True(response.Success);
        Assert.Equal(1100m, response.NewBalance);
        
        var ledgerEntry = await _dbContext.Ledger.FirstOrDefaultAsync(l => l.IdempotencyKey == idempotencyKey);
        Assert.NotNull(ledgerEntry);
        Assert.Equal(100m, ledgerEntry.Amount);
    }

    [Fact]
    public async Task DepositAsync_WithDuplicateIdempotencyKey_ReturnsCachedResponse()
    {
        // Arrange
        var accountId = _dbContext.Accounts.First().Id;
        var idempotencyKey = Guid.NewGuid().ToString();

        // Act - First deposit
        var response1 = await _service.DepositAsync(accountId, 100m, idempotencyKey, CancellationToken.None);
        var balanceAfterFirst = response1.NewBalance;

        // Act - Duplicate request with same idempotency key
        var response2 = await _service.DepositAsync(accountId, 100m, idempotencyKey, CancellationToken.None);

        // Assert - Should return same result without double-depositing
        Assert.Equal(balanceAfterFirst, response2.NewBalance);
        Assert.Single(_dbContext.Ledger.Where(l => l.IdempotencyKey == idempotencyKey));
    }

    [Fact]
    public async Task DepositAsync_WithInvalidAmount_ThrowsArgumentException()
    {
        // Arrange
        var accountId = _dbContext.Accounts.First().Id;

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.DepositAsync(accountId, -100m, null, CancellationToken.None)
        );
    }

    [Fact]
    public async Task DepositAsync_WithNonExistentAccount_ThrowsInvalidOperationException()
    {
        // Arrange
        var nonExistentAccountId = Guid.NewGuid();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.DepositAsync(nonExistentAccountId, 100m, null, CancellationToken.None)
        );
    }
}
```

### 1.3 Concurrency Testing
```csharp
[Fact]
public async Task DepositAsync_WithConcurrentDeposits_HandlesConcurrencyException()
{
    // Arrange
    var accountId = _dbContext.Accounts.First().Id;
    var service1 = new DepositService(_dbContext);
    var service2 = new DepositService(_dbContext);

    // Act - Two concurrent deposits
    var task1 = service1.DepositAsync(accountId, 100m, Guid.NewGuid().ToString(), CancellationToken.None);
    var task2 = service2.DepositAsync(accountId, 200m, Guid.NewGuid().ToString(), CancellationToken.None);

    // One should succeed, the other should be retried by client
    var results = await Task.WhenAll(task1, task2);

    // Assert
    Assert.All(results, r => Assert.True(r.Success));
    var account = await _dbContext.Accounts.FindAsync(accountId);
    Assert.Equal(1300m, account!.Balance); // 1000 + 100 + 200
}
```

### 1.4 Endpoint Tests (FastEndpoints)

```csharp
public class DepositEndpointTests : IAsyncLifetime
{
    private AppDbContext _dbContext = null!;
    private DepositEndpoint _endpoint = null!;
    private Mock<IDepositService> _mockService = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"AtmDb_{Guid.NewGuid()}")
            .Options;

        _dbContext = new AppDbContext(options);
        _mockService = new Mock<IDepositService>();

        var account = new Account { Id = Guid.NewGuid(), Balance = 1000m };
        _dbContext.Accounts.Add(account);
        await _dbContext.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
    }

    [Fact]
    public async Task Deposit_WithValidRequest_Returns200OkWithResponse()
    {
        // Arrange
        var accountId = _dbContext.Accounts.First().Id;
        var request = new DepositRequest { AccountId = accountId, Amount = 100m };
        
        _mockService
            .Setup(s => s.DepositAsync(It.IsAny<Guid>(), It.IsAny<decimal>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DepositResponse { Success = true, NewBalance = 1100m });

        // Act
        var response = await _endpoint.ExecuteAsync(request, CancellationToken.None);

        // Assert
        Assert.NotNull(response);
        Assert.True(response.Success);
        Assert.Equal(1100m, response.NewBalance);
    }

    [Fact]
    public async Task Deposit_WithMissingIdempotencyKey_StillProcesses()
    {
        // Arrange - No X-Idempotency-Key header
        var accountId = _dbContext.Accounts.First().Id;
        var request = new DepositRequest { AccountId = accountId, Amount = 100m };

        // Act
        var response = await _endpoint.ExecuteAsync(request, CancellationToken.None);

        // Assert - Should still process (optional protection)
        Assert.NotNull(response);
    }
}
```

### 1.5 Validator Tests

```csharp
public class DepositValidatorTests
{
    private readonly DepositValidator _validator = new();

    [Fact]
    public void DepositValidator_WithValidRequest_PassesValidation()
    {
        // Arrange
        var request = new DepositRequest
        {
            AccountId = Guid.NewGuid(),
            Amount = 100m
        };

        // Act
        var result = _validator.Validate(request);

        // Assert
        Assert.True(result.IsValid);
    }

    [Fact]
    public void DepositValidator_WithAmountZero_FailsValidation()
    {
        // Arrange
        var request = new DepositRequest { AccountId = Guid.NewGuid(), Amount = 0m };

        // Act
        var result = _validator.Validate(request);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Amount");
    }

    [Fact]
    public void DepositValidator_WithAmountNegative_FailsValidation()
    {
        // Arrange
        var request = new DepositRequest { AccountId = Guid.NewGuid(), Amount = -50m };

        // Act
        var result = _validator.Validate(request);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public void DepositValidator_WithAmountAboveMaximum_FailsValidation()
    {
        // Arrange
        var request = new DepositRequest { AccountId = Guid.NewGuid(), Amount = 101000m };

        // Act
        var result = _validator.Validate(request);

        // Assert
        Assert.False(result.IsValid);
    }
}
```

## 2. Integration Tests

### 2.1 End-to-End Deposit Flow
```csharp
public class DepositIntegrationTests : IAsyncLifetime
{
    private AppDbContext _dbContext = null!;
    private IDepositService _service = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"AtmDb_{Guid.NewGuid()}")
            .Options;

        _dbContext = new AppDbContext(options);
        _service = new DepositService(_dbContext);

        var account = new Account { Id = Guid.NewGuid(), Balance = 1000m };
        _dbContext.Accounts.Add(account);
        await _dbContext.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
    }

    [Fact]
    public async Task CompleteDepositFlow_CreatesLedgerEntryAndUpdatesBalance()
    {
        // Arrange
        var accountId = _dbContext.Accounts.First().Id;
        var idempotencyKey = Guid.NewGuid().ToString();

        // Act
        var response = await _service.DepositAsync(accountId, 100m, idempotencyKey, CancellationToken.None);

        // Assert
        Assert.True(response.Success);
        Assert.Equal(1100m, response.NewBalance);

        // Verify ledger entry
        var ledgerEntry = await _dbContext.Ledger.FirstOrDefaultAsync(l => l.IdempotencyKey == idempotencyKey);
        Assert.NotNull(ledgerEntry);
        Assert.Equal(TransactionType.Deposit, ledgerEntry.Type);
        Assert.Equal(100m, ledgerEntry.Amount);
        Assert.Equal(idempotencyKey, ledgerEntry.IdempotencyKey);

        // Verify account balance updated
        var account = await _dbContext.Accounts.FindAsync(accountId);
        Assert.Equal(1100m, account!.Balance);
    }
}
```

## 3. Blazor Component Testing (xUnit)

### 3.1 Component Test Setup
```csharp
public class DepositPageTests : IAsyncLifetime
{
    private TestContext? _testContext;
    private Mock<HttpClient> _mockHttpClient = null!;

    public async Task InitializeAsync()
    {
        _mockHttpClient = new Mock<HttpClient>();
        _testContext = new TestContext();
        _testContext.Services.AddScoped(_ => _mockHttpClient.Object);
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _testContext?.Dispose();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task DepositPage_OnInitialize_LoadsAccountsList()
    {
        // Arrange
        var accounts = new List<AccountDto>
        {
            new() { Id = Guid.NewGuid() },
            new() { Id = Guid.NewGuid() }
        };

        // Mock HTTP response
        _mockHttpClient
            .Setup(http => http.GetFromJsonAsync<List<AccountDto>>(
                It.IsAny<string>(),
                It.IsAny<JsonSerializerOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(accounts);

        // Act
        var cut = _testContext!.RenderComponent<Deposit>();
        await cut.InvokeAsync(() => cut.Instance.OnInitializedAsync());

        // Assert
        cut.WaitForAssertion(() =>
            Assert.Equal(2, cut.Instance.Accounts.Count)
        );
    }
}
```

## 4. Test Coverage Expectations

### 4.1 Backend Coverage
- **Services:** Aim for 90% coverage
  - Happy path (valid input)
  - Error cases (invalid input, not found, concurrency)
  - Idempotency (duplicate requests)
- **Endpoints:** Aim for 80% coverage
  - Success paths (200 OK)
  - Error paths (400, 404, 409)
  - Status codes and response format
- **Validators:** 100% coverage
  - All validation rules
  - Boundary values
  - Invalid inputs

### 4.2 Never Test
- Framework code (EF Core, FastEndpoints internals)
- Third-party libraries (Moq, xUnit)
- Trivial getters/setters

## 5. Testing Checklist

Before committing code, ensure:

- [ ] All public endpoints have corresponding tests
- [ ] Service layer tests cover happy path + error cases
- [ ] Idempotency logic is tested (duplicate requests return same result)
- [ ] Concurrency handling is tested (row version conflicts)
- [ ] Validators test all rules and boundary values
- [ ] Error responses return correct HTTP status codes (400, 404, 409)
- [ ] Ledger entries are immutable (append-only)
- [ ] All database operations use fresh in-memory context
- [ ] No hardcoded test data (use Guid.NewGuid())
- [ ] Test names follow convention: `{Method}_{Condition}_{Expected}`
- [ ] Tests are isolated (one behavior per test)

## 6. Common Testing Patterns to Avoid

❌ **Don't Do This:**
1. **Sharing DbContext across tests** – Each test gets a fresh in-memory database
2. **Mocking the system under test** – Only mock external dependencies (HttpClient, external services)
3. **Multiple logical paths in one test** – One behavior per test method
4. **Testing framework code** – Don't test EF Core or FastEndpoints internals
5. **Hardcoding test data** – Use `Guid.NewGuid()` and fresh entities per test
6. **Not testing error scenarios** – Always test unhappy paths
7. **Skipping idempotency tests** – Idempotency is critical
8. **Not testing concurrency** – Row version conflicts must be handled
9. **Trusting client-side validation** – Always test server-side validation
10. **Async without proper awaiting** – Always use `await` and proper async patterns
