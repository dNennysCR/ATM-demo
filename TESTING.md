# ATM Demo - Integration Testing Guide

**Last Updated**: 2026-07-27  
**Test Coverage**: Phase 5 - All endpoints with happy path, error cases, and edge cases

---

## Prerequisites

1. Start the API server:
   ```bash
   cd src/ATM.Api
   dotnet run
   # Server runs on http://localhost:5037
   ```

2. The Blazor client can be started separately:
   ```bash
   cd src/ATM.Client
   dotnet run
   # Client runs on https://localhost:5001
   ```

3. Use VS Code REST Client or Postman to execute requests in `tests/api-requests.http`

---

## Initial State

Two test accounts are seeded on startup:

| Account ID | Number | Type | Initial Balance |
|------------|--------|------|-----------------|
| 00000000-0000-0000-0000-000000000001 | ACC-00001 | Checking | $1,000.00 |
| 00000000-0000-0000-0000-000000000002 | ACC-00002 | Savings | $5,000.00 |

---

## Test Cases

### **Task 5.1: Deposit Operation (Happy Path)**

✅ **Test**: Successful deposit to Checking account
- **Endpoint**: `POST /api/accounts/deposit`
- **Request**: `{ "accountId": "00000000-0000-0000-0000-000000000001", "amount": 100.50 }`
- **Expected**: HTTP 200, new balance = $1,100.50
- **Verify**: Transaction record created with type=Deposit

✅ **Test**: Successful deposit to Savings account
- **Endpoint**: `POST /api/accounts/deposit`
- **Request**: `{ "accountId": "00000000-0000-0000-0000-000000000002", "amount": 250.00 }`
- **Expected**: HTTP 200, new balance = $5,250.00

---

### **Task 5.2: Withdraw Operation (Happy Path)**

✅ **Test**: Successful withdrawal from Checking account
- **Endpoint**: `POST /api/accounts/withdraw`
- **Request**: `{ "accountId": "00000000-0000-0000-0000-000000000001", "amount": 50.25 }`
- **Expected**: HTTP 200, new balance = $949.75
- **Verify**: Transaction record created with type=Withdrawal

✅ **Test**: Successful withdrawal from Savings account
- **Endpoint**: `POST /api/accounts/withdraw`
- **Request**: `{ "accountId": "00000000-0000-0000-0000-000000000002", "amount": 100.00 }`
- **Expected**: HTTP 200, new balance = $4,900.00

---

### **Task 5.3: Transfer Operation (Happy Path)**

✅ **Test**: Successful transfer from Checking to Savings
- **Endpoint**: `POST /api/accounts/transfer`
- **Request**: `{ "sourceAccountId": "...-0001", "targetAccountId": "...-0002", "amount": 250.00 }`
- **Expected**: HTTP 200
- **Verify**: 
  - Source balance decreases by 250
  - Target balance increases by 250
  - Two transaction records created (TransferOut, TransferIn)

✅ **Test**: Successful transfer from Savings to Checking
- **Endpoint**: `POST /api/accounts/transfer`
- **Request**: `{ "sourceAccountId": "...-0002", "targetAccountId": "...-0001", "amount": 100.00 }`
- **Expected**: HTTP 200

---

### **Task 5.4: Get Overview (Happy Path)**

✅ **Test**: Retrieve all accounts with transaction history
- **Endpoint**: `GET /api/accounts/overview`
- **Expected**: HTTP 200 with AccountOverviewResponse
- **Verify**: 
  - Both accounts returned
  - Each account shows correct balance
  - Recent transactions (max 10) listed per account
  - Transactions ordered by timestamp DESC

---

### **Task 5.5: Validation Errors (400 Bad Request)**

❌ **Test**: Deposit with zero amount
- **Request**: `{ "accountId": "...-0001", "amount": 0 }`
- **Expected**: HTTP 400, error code=VALIDATION_ERROR

❌ **Test**: Deposit with negative amount
- **Request**: `{ "accountId": "...-0001", "amount": -100.00 }`
- **Expected**: HTTP 400, error code=VALIDATION_ERROR

❌ **Test**: Deposit with > 2 decimal places
- **Request**: `{ "accountId": "...-0001", "amount": 100.999 }`
- **Expected**: HTTP 400, error code=VALIDATION_ERROR

❌ **Test**: Withdraw with zero amount
- **Request**: `{ "accountId": "...-0001", "amount": 0 }`
- **Expected**: HTTP 400

❌ **Test**: Transfer with source == target
- **Request**: `{ "sourceAccountId": "...-0001", "targetAccountId": "...-0001", "amount": 100.00 }`
- **Expected**: HTTP 400, error code=VALIDATION_ERROR

❌ **Test**: Missing required fields
- **Request**: `{ "amount": 100.00 }` (missing accountId)
- **Expected**: HTTP 400, error code=VALIDATION_ERROR

---

### **Task 5.6: Not Found Errors (404)**

❌ **Test**: Deposit to non-existent account
- **Request**: `{ "accountId": "00000000-0000-0000-0000-000000000999", "amount": 100.00 }`
- **Expected**: HTTP 404, error code=ACCOUNT_NOT_FOUND, message="Account not found"

❌ **Test**: Withdraw from non-existent account
- **Request**: `{ "accountId": "00000000-0000-0000-0000-000000000999", "amount": 100.00 }`
- **Expected**: HTTP 404, error code=ACCOUNT_NOT_FOUND

❌ **Test**: Transfer from non-existent source account
- **Request**: `{ "sourceAccountId": "...-0999", "targetAccountId": "...-0001", "amount": 100.00 }`
- **Expected**: HTTP 404, error code=ACCOUNT_NOT_FOUND

❌ **Test**: Transfer to non-existent target account
- **Request**: `{ "sourceAccountId": "...-0001", "targetAccountId": "...-0999", "amount": 100.00 }`
- **Expected**: HTTP 404, error code=ACCOUNT_NOT_FOUND

---

### **Task 5.7: Insufficient Funds (400 Bad Request)**

❌ **Test**: Withdraw more than available balance
- **Setup**: Account has $100.00
- **Request**: `{ "accountId": "...-0001", "amount": 999999.99 }`
- **Expected**: HTTP 400, error code=INSUFFICIENT_FUNDS, message="Insufficient funds"

❌ **Test**: Transfer more than available balance
- **Setup**: Checking account has $100.00
- **Request**: `{ "sourceAccountId": "...-0001", "targetAccountId": "...-0002", "amount": 999999.99 }`
- **Expected**: HTTP 400, error code=INSUFFICIENT_FUNDS

---

### **Task 5.8: Idempotency (X-Idempotency-Key)**

✅ **Test**: Same request twice with same idempotency key returns same result
- **Step 1**: POST deposit with `X-Idempotency-Key: test-key-001`, amount=$100
  - Response: HTTP 200, transaction ID = abc123
- **Step 2**: POST same request with same `X-Idempotency-Key: test-key-001`
  - Response: HTTP 200, transaction ID = abc123 (cached response)
  - Verify: Only ONE transaction record exists in database

✅ **Test**: Different idempotency key creates new transaction
- **Step 1**: POST deposit with `X-Idempotency-Key: key-A`, amount=$100
- **Step 2**: POST same amount with `X-Idempotency-Key: key-B`, amount=$100
- **Expected**: Two separate transaction records exist

---

### **Task 5.9: Concurrency Handling (409 Conflict)**

✅ **Test**: Concurrent updates to same account (simulated)
- **Scenario**: Two simultaneous requests modify the same account
- **Expected**: One succeeds (200), one fails with HTTP 409
- **Error Code**: CONCURRENCY_CONFLICT
- **Message**: "Account was modified by another request. Please retry."

---

### **Task 5.10: Transaction Integrity**

✅ **Test**: Transfer is all-or-nothing (atomic)
- **Scenario**: Transfer $100 from Checking to Savings
- **Verify**:
  - Both accounts updated in single transaction
  - If transfer fails midway, both balances remain unchanged
  - Two transaction records created (TransferOut, TransferIn) or neither

✅ **Test**: Account balances always remain non-negative
- **Setup**: Checking account with $100
- **Request**: Withdraw $150
- **Expected**: HTTP 400 (insufficient funds), balance unchanged at $100

---

## Running the Tests

### Using VS Code REST Client

1. Install "REST Client" extension by Huachao Mao
2. Open `tests/api-requests.http`
3. Click "Send Request" above each test
4. Verify response status and body

### Using cURL

```bash
# Get Overview
curl http://localhost:5037/api/accounts/overview

# Deposit
curl -X POST http://localhost:5037/api/accounts/deposit \
  -H "Content-Type: application/json" \
  -H "X-Idempotency-Key: test-key-001" \
  -d '{"accountId":"00000000-0000-0000-0000-000000000001","amount":100.50}'

# Withdraw
curl -X POST http://localhost:5037/api/accounts/withdraw \
  -H "Content-Type: application/json" \
  -H "X-Idempotency-Key: test-key-002" \
  -d '{"accountId":"00000000-0000-0000-0000-000000000001","amount":50.25}'

# Transfer
curl -X POST http://localhost:5037/api/accounts/transfer \
  -H "Content-Type: application/json" \
  -H "X-Idempotency-Key: test-key-003" \
  -d '{"sourceAccountId":"00000000-0000-0000-0000-000000000001","targetAccountId":"00000000-0000-0000-0000-000000000002","amount":250.00}'
```

### Using Postman

Import the collection (coming in Phase 5.1):

```json
{
  "info": { "name": "ATM Demo", "version": "1.0" },
  "item": [
    {
      "name": "Get Overview",
      "request": { "method": "GET", "url": "http://localhost:5037/api/accounts/overview" }
    }
  ]
}
```

---

## Test Results Checklist

- [ ] All happy path tests pass (5.1-5.4)
- [ ] All validation error tests return 400 (5.5)
- [ ] All not-found tests return 404 (5.6)
- [ ] Insufficient funds returns 400 (5.7)
- [ ] Idempotency works correctly (5.8)
- [ ] Concurrency handling returns 409 (5.9)
- [ ] Transaction integrity maintained (5.10)
- [ ] Database balances match response balances
- [ ] All error responses include proper error codes
- [ ] No unexpected exceptions or 500 errors

---

## Success Criteria

✅ **All 10 test tasks pass**
✅ **0 unexpected 500 errors**
✅ **Response times < 500ms under normal load**
✅ **Account balances always consistent**
✅ **Transaction history complete and accurate**
✅ **Idempotency working correctly**
✅ **Concurrency handled gracefully**
