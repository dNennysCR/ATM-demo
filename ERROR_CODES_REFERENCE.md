# ATM API - Error Codes Reference

## Overview

All API errors follow [RFC 7807 - Problem Details](https://tools.ietf.org/html/rfc7807) format with the following structure:

```json
{
  "type": "https://api.example.com/errors/{error-code}",
  "title": "Human-Readable Title",
  "status": 400,
  "detail": "Detailed explanation of what went wrong",
  "instance": "/api/accounts/deposit"
}
```

---

## Error Codes by Category

### Validation Errors (HTTP 400)

#### `validation-error`
**When**: Request contains invalid data

**Common Causes**:
- Amount ≤ $0.00
- Amount has > 2 decimal places (e.g., $100.999)
- Required field is missing
- Invalid GUID format

**Example**:
```json
{
  "type": "https://api.example.com/errors/validation-error",
  "title": "Validation Error",
  "status": 400,
  "detail": "Amount must be greater than $0.00"
}
```

**Client Action**: Display error to user, ask to correct input

---

#### `insufficient-funds`
**When**: Attempting to withdraw/transfer more than account balance

**Common Causes**:
- Withdrawal amount > current balance
- Transfer amount > source account balance
- Overdraft not allowed

**Example**:
```json
{
  "type": "https://api.example.com/errors/insufficient-funds",
  "title": "Insufficient Funds",
  "status": 400,
  "detail": "Insufficient funds. Balance: $100, Requested: $250"
}
```

**Client Action**: Show available balance, ask user to enter lower amount

---

### Not Found Errors (HTTP 404)

#### `account-not-found`
**When**: Account ID doesn't exist or is invalid

**Common Causes**:
- Typo in account ID
- Account was deleted (shouldn't happen in demo)
- Wrong account ID format

**Example**:
```json
{
  "type": "https://api.example.com/errors/account-not-found",
  "title": "Account Not Found",
  "status": 404,
  "detail": "Account not found"
}
```

**Client Action**: Verify account ID, refresh account list, try again

---

### Concurrency Errors (HTTP 409)

#### `concurrency-conflict`
**When**: Account was modified by another request

**Common Causes**:
- Simultaneous requests to same account
- Network delay causing late arrival of request
- Another user modified account (in multi-user scenario)

**Example**:
```json
{
  "type": "https://api.example.com/errors/concurrency-conflict",
  "title": "Concurrency Conflict",
  "status": 409,
  "detail": "Account was modified by another request. Please retry."
}
```

**Client Action**: Show message to user, reload account data, allow retry

---

### Server Errors (HTTP 500)

#### `internal-server-error`
**When**: Unexpected server-side error

**Common Causes**:
- Database connection failure
- Unexpected exception
- Server misconfiguration

**Example**:
```json
{
  "type": "https://api.example.com/errors/internal-server-error",
  "title": "Internal Server Error",
  "status": 500,
  "detail": "An unexpected error occurred. Please try again."
}
```

**Client Action**: Notify user, log error, retry after delay

---

## Error Code Mapping

| Error Code | HTTP Status | Category | User-Friendly Message |
|-----------|------------|----------|----------------------|
| validation-error | 400 | Input | "Please check your input and try again" |
| insufficient-funds | 400 | Business Logic | "Your account doesn't have enough funds" |
| account-not-found | 404 | Not Found | "This account doesn't exist" |
| concurrency-conflict | 409 | Conflict | "Account was modified. Please try again" |
| internal-server-error | 500 | Server | "Something went wrong. Please try again later" |

---

## Handling Errors in Client Code

### JavaScript/TypeScript Example

```typescript
try {
  const response = await fetch('/api/accounts/deposit', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ accountId, amount })
  });

  if (!response.ok) {
    const error = await response.json();
    
    switch (error.type) {
      case 'https://api.example.com/errors/validation-error':
        showUserMessage('Please check your input');
        break;
      case 'https://api.example.com/errors/insufficient-funds':
        showUserMessage('Insufficient funds');
        break;
      case 'https://api.example.com/errors/account-not-found':
        showUserMessage('Account not found');
        break;
      case 'https://api.example.com/errors/concurrency-conflict':
        showUserMessage('Account was modified. Retrying...');
        // Retry with exponential backoff
        break;
      default:
        showUserMessage('An error occurred');
    }
    return;
  }

  const result = await response.json();
  showSuccessMessage('Operation completed');
} catch (err) {
  showUserMessage('Network error');
}
```

### C# Example (AtmApiClient)

```csharp
try {
  var response = await _httpClient.PostAsJsonAsync(
    "/api/accounts/deposit", request);
  
  if (!response.IsSuccessStatusCode) {
    var error = await response.Content
      .ReadAsAsync<ProblemDetails>();
    
    switch (error.Type) {
      case "https://api.example.com/errors/validation-error":
        throw new ValidationException(error.Detail);
      case "https://api.example.com/errors/insufficient-funds":
        throw new InsufficientFundsException(error.Detail);
      case "https://api.example.com/errors/account-not-found":
        throw new AccountNotFoundException(error.Detail);
      // ... more cases
    }
  }
  
  return await response.Content
    .ReadAsAsync<DepositResponse>();
} catch (Exception ex) {
  _logger.LogError(ex, "Deposit failed");
  throw;
}
```

---

## Best Practices

### For API Developers

1. **Always include `detail` field** with specific information
2. **Use exact error codes** from this reference
3. **Include `instance`** showing the endpoint that failed
4. **Log all errors** on server for debugging
5. **Don't expose sensitive information** in error messages

### For Client Developers

1. **Always check `status` code** first
2. **Parse error `type`** to determine handling strategy
3. **Show user-friendly messages** from `title` field
4. **Include `detail` only for debugging**
5. **Implement retry logic** for 409 and 500 errors
6. **Clear previous errors** when user corrects input

### For Users

1. **Read error message carefully** - it explains what's wrong
2. **Validation errors**: Check your input and correct it
3. **Insufficient funds**: Use lower amount
4. **Account not found**: Verify account ID from overview
5. **Concurrency conflict**: Refresh and try again (shouldn't happen in demo)
6. **Server error**: Wait a moment and retry

---

## Common Error Scenarios

### Scenario 1: User enters negative amount
```json
Request: { "accountId": "...", "amount": -50.00 }

Response:
{
  "type": "https://api.example.com/errors/validation-error",
  "title": "Validation Error",
  "status": 400,
  "detail": "Amount must be greater than $0.00"
}

User Message: "Please enter an amount greater than $0.00"
```

### Scenario 2: User enters too many decimals
```json
Request: { "accountId": "...", "amount": 50.123 }

Response:
{
  "type": "https://api.example.com/errors/validation-error",
  "title": "Validation Error",
  "status": 400,
  "detail": "Amount must have a maximum of 2 decimal places"
}

User Message: "Amounts must have at most 2 decimal places"
```

### Scenario 3: Insufficient balance
```json
Request: { "accountId": "...", "amount": 5000.00 }
Current Balance: $100.00

Response:
{
  "type": "https://api.example.com/errors/insufficient-funds",
  "title": "Insufficient Funds",
  "status": 400,
  "detail": "Insufficient funds. Balance: $100, Requested: $5000"
}

User Message: "You don't have enough funds (Balance: $100)"
```

### Scenario 4: Wrong account ID
```json
Request: { "accountId": "invalid-guid", "amount": 50.00 }

Response:
{
  "type": "https://api.example.com/errors/account-not-found",
  "title": "Account Not Found",
  "status": 404,
  "detail": "Account not found"
}

User Message: "This account doesn't exist. Check the account ID and try again"
```

---

## Debugging Tips

### How to find your account ID
1. Go to Overview page
2. Look at "Account ID" field for each account
3. Copy the full ID (should be a GUID like `550e8400-e29b-41d4-a716-446655440000`)

### How to check current balance
1. Go to Overview page
2. View "Balance" field for your account
3. Verify you have enough funds before withdrawing/transferring

### How to retry a failed operation
1. Read the error message
2. Correct the issue (fix input, wait for retry, etc.)
3. Try the operation again

---

## Support

If you encounter an error not listed here:
1. Note the exact error code and message
2. Check the API logs for more details
3. Verify your input data
4. Try refreshing the page and retrying

For persistent issues, review:
- [TESTING.md](./TESTING.md) - Test scenarios and edge cases
- [CLAUDE.md](./CLAUDE.md) - Development guidelines
- API logs on the server
