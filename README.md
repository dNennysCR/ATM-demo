# ATM Demo

A modern, web-based ATM application built with **.NET 10**, **Blazor WebAssembly**, and **EF Core**.

A demonstration of real-time account management with deposit, withdrawal, and transfer operations featuring optimistic locking and idempotency for safe concurrent transactions.

## Tech Stack

- **Backend**: .NET 10 / C# 13
- **Framework**: FastEndpoints + EF Core
- **Frontend**: Blazor WebAssembly
- **Database**: SQLite (in-memory)
- **Validation**: FluentValidation
- **Architecture**: Vertical Slice Architecture (REPR Pattern)

## Quick Start

### Prerequisites
- .NET 10 SDK ([Download](https://dotnet.microsoft.com/download/dotnet/10.0))
- Visual Studio 2022 (v17.10+) or VS Code

### Run the Application

```bash
cd src/ATM.Api
dotnet run
# Frontend auto-runs via Blazor WASM (https://localhost:5001)
```

Open your browser and navigate to `https://localhost:5001`.

## Project Structure

```
src/
├── ATM.Contracts/
│   └── Dtos/               Request/Response DTOs (shared)
│
├── ATM.Api/
│   ├── Features/           Vertical slices per operation
│   │   ├── Deposit/
│   │   ├── Withdraw/
│   │   ├── Transfer/
│   │   └── GetOverview/
│   ├── Infrastructure/     Middleware & utilities
│   │   ├── Idempotency/    Request caching
│   │   └── ExceptionHandlers/
│   └── Program.cs          DI & middleware configuration
│
└── ATM.Client/
    ├── Pages/              Blazor pages
    │   ├── Overview.razor
    │   ├── Deposit.razor
    │   ├── Withdraw.razor
    │   └── Transfer.razor
    ├── Components/         Reusable components
    ├── Services/           HTTP client & notifications
    └── wwwroot/            Static assets
```

## API Endpoints

### Deposit Funds
```http
POST /api/accounts/deposit
Content-Type: application/json
X-Idempotency-Key: {uuid}

{
  "accountId": "guid",
  "amount": 100.50
}

Response: 200 OK
{
  "accountId": "guid",
  "accountNumber": "ACC-00001",
  "newBalance": 1100.50,
  "transactionId": "guid"
}
```

### Withdraw Funds
```http
POST /api/accounts/withdraw
Content-Type: application/json
X-Idempotency-Key: {uuid}

{
  "accountId": "guid",
  "amount": 50.25
}

Response: 200 OK
{
  "accountId": "guid",
  "accountNumber": "ACC-00001",
  "newBalance": 1050.25,
  "transactionId": "guid"
}
```

### Transfer Between Accounts
```http
POST /api/accounts/transfer
Content-Type: application/json
X-Idempotency-Key: {uuid}

{
  "sourceAccountId": "guid",
  "targetAccountId": "guid",
  "amount": 250.00
}

Response: 200 OK
{
  "transferId": "guid",
  "sourceAccountId": "guid",
  "sourceNewBalance": 750.00,
  "targetAccountId": "guid",
  "targetNewBalance": 5250.00,
  "amount": 250.00
}
```

### Get Account Overview
```http
GET /api/accounts/overview

Response: 200 OK
{
  "accounts": [
    {
      "id": "guid",
      "accountType": "Checking",
      "accountNumber": "ACC-00001",
      "balance": 1000.00,
      "transactions": [
        {
          "id": "guid",
          "type": "Deposit",
          "amount": 100.00,
          "description": "Deposit",
          "sourceAccountId": null,
          "targetAccountId": null,
          "timestampUtc": "2026-07-27T10:30:00Z"
        }
      ]
    }
  ]
}
```

## Error Handling

All API errors follow [RFC 7807 - Problem Details](https://tools.ietf.org/html/rfc7807):

```json
{
  "type": "https://api.example.com/errors/validation-error",
  "title": "Validation Error",
  "status": 400,
  "detail": "Amount must be greater than $0.00",
  "instance": "/api/accounts/deposit"
}
```

### Error Codes & HTTP Status

| Status | Error | Meaning |
|--------|-------|---------|
| 200 | Success | Operation completed |
| 400 | validation-error | Invalid input (amount ≤ 0, > 2 decimals, etc.) |
| 400 | insufficient-funds | Account balance too low for withdrawal |
| 404 | account-not-found | Account ID doesn't exist |
| 409 | concurrency-conflict | Account modified by another request |
| 500 | internal-server-error | Unexpected server error |

## Features

### ✅ Account Management
- View all accounts with balances
- See transaction history (10 most recent per account)
- Real-time balance updates

### ✅ Transactions
- **Deposit**: Add funds to account
- **Withdraw**: Remove funds with balance check
- **Transfer**: Move funds between accounts (atomic)

### ✅ Data Integrity
- Optimistic concurrency control (409 on conflict)
- All monetary amounts use `decimal(18,2)` precision
- Transactional consistency for multi-step operations
- Immutable transaction ledger

### ✅ Idempotency
- `X-Idempotency-Key` header support on all mutations
- Prevent duplicate transactions on network retries
- Response caching (1 hour TTL)

### ✅ Error Handling
- Comprehensive validation
- RFC 7807 error responses
- Clear error messages for all failure scenarios

## Testing

### Manual Testing with cURL

```bash
# Get overview
curl http://localhost:5037/api/accounts/overview

# Deposit $100
curl -X POST http://localhost:5037/api/accounts/deposit \
  -H "Content-Type: application/json" \
  -H "X-Idempotency-Key: test-key-001" \
  -d '{
    "accountId": "00000000-0000-0000-0000-000000000001",
    "amount": 100.00
  }'

# Withdraw $50
curl -X POST http://localhost:5037/api/accounts/withdraw \
  -H "Content-Type: application/json" \
  -H "X-Idempotency-Key: test-key-002" \
  -d '{
    "accountId": "00000000-0000-0000-0000-000000000001",
    "amount": 50.00
  }'
```

### Using REST Client Extension

See `tests/api-requests.http` for comprehensive test cases.

## Architecture Decisions

### Vertical Slice Architecture
Each feature (Deposit, Withdraw, etc.) is self-contained in its own folder with:
- Request/Response DTOs
- Validator
- Endpoint handler

Benefits:
- ✅ Easy to understand feature logic
- ✅ Minimal cross-feature dependencies
- ✅ Simple to add new features
- ✅ Clear responsibility boundaries

### In-Memory SQLite
- ✅ No external database needed
- ✅ Fast for development & testing
- ✅ Data resets on app restart
- ✅ Easy to upgrade to persistent DB

### Optimistic Concurrency Control
Using `Version` token (long) to detect concurrent modifications:
- Accounts have version that increments on each update
- Concurrent update attempts throw `DbUpdateConcurrencyException`
- Client receives 409 Conflict and can retry

## Validation Rules

### Monetary Amounts
- Must be > $0.00
- Must have maximum 2 decimal places
- Examples: ✅ 100.00, ✅ 50.25, ❌ 0, ❌ 100.999

### Account Operations
- Source and target must be different (transfer)
- Withdrawal amount ≤ current balance
- All operations require valid account ID

## Development

### Add New Feature

1. Create folder: `src/ATM.Api/Features/NewFeature/`
2. Add endpoint: `NewFeatureEndpoint.cs`
3. Add validator: `NewFeatureValidator.cs`
4. Add DTOs in `ATM.Contracts/Dtos/`
5. Follow existing patterns in other features

### Build & Test
```bash
# Build all projects
dotnet build src

# Run tests
dotnet test

# Build release
dotnet build src --configuration Release
```

## Contributing

1. **Read [CLAUDE.md](./CLAUDE.md)** for architecture, coding standards, and patterns
2. **Check [refined-spec.md](./initial-definitions/refined-spec.md)** for feature requirements
3. **Follow Vertical Slice pattern** for new features: each feature gets its own folder under `Features/` with endpoint, validator, and DTOs
4. **Run tests** and verify the app works before committing

## Known Limitations

- **In-memory database**: Data resets on app restart
- **Single-user**: No authentication/authorization
- **No audit logging**: Transactions not logged to external system
- **No rate limiting**: No throttling on API requests
- **No API versioning**: Version 1 only

## Future Enhancements

- [ ] Persistent database (SQL Server, PostgreSQL)
- [ ] User authentication & authorization
- [ ] Audit logging & compliance reporting
- [ ] API versioning support
- [ ] Rate limiting & throttling
- [ ] Email notifications
- [ ] Mobile app support
- [ ] Advanced reporting & analytics

## Code Standards

- **C# 13** with latest language features
- **Top-level statements** in namespace declarations
- **Async/await** throughout (no blocking calls)
- **FluentValidation** for input validation
- **Domain-driven design** (aggregate roots, value objects)
- **Null safety** (nullable reference types enabled)

## Documentation

- [Implementation Summary](./IMPLEMENTATION_SUMMARY.md) - Complete implementation details
- [Testing Guide](./TESTING.md) - Comprehensive test cases
- [CLAUDE.md](./CLAUDE.md) - Development guidelines & standards
- [Gaps Fixed](./GAPS_FOUND_AND_FIXED.md) - Issues resolved during development

## Support

For issues or questions, refer to:
- CLAUDE.md for development guidelines
- Code comments for implementation details
- Test cases for usage examples

---

**Version**: 1.0  
**Last Updated**: 2026-07-28  
**Status**: Production-Ready
