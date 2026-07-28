# ATM Demo - API Endpoint Test Script
# Tests all 4 endpoints with sample data

Write-Host "======================================"
Write-Host "ATM Demo - Endpoint Test Script"
Write-Host "======================================"
Write-Host ""

# Start the API in background
Write-Host "[1/6] Starting API server..."
$apiProcess = Start-Process -FilePath "dotnet" -ArgumentList "run", "--launch-profile", "http" `
    -WorkingDirectory "c:\GAP\atm-demo\src\ATM.Api" `
    -PassThru -NoNewWindow

Write-Host "[OK] API process started (PID: $($apiProcess.Id))"
Write-Host ""

# Wait for API to be ready
Write-Host "[2/6] Waiting for API to be ready..."
$ready = $false
$retries = 0
while (-not $ready -and $retries -lt 20) {
    try {
        $response = Invoke-WebRequest -Uri "http://localhost:5037/api/accounts/overview" `
            -Method Get -TimeoutSec 2 -ErrorAction Stop
        $ready = $true
        Write-Host "[OK] API is ready!"
    } catch {
        $retries++
        Write-Host "  Waiting... (attempt $retries/20)"
        Start-Sleep -Seconds 1
    }
}

if (-not $ready) {
    Write-Host "[FAIL] API failed to start. Stopping test."
    Stop-Process -Id $apiProcess.Id -Force
    exit 1
}
Write-Host ""

# Test 1: Get Overview
Write-Host "[3/6] Testing GET /api/accounts/overview..."
try {
    $response = Invoke-RestMethod -Uri "http://localhost:5037/api/accounts/overview" `
        -Method Get -ErrorAction Stop
    Write-Host "[OK] Status: 200 OK"
    Write-Host "  Accounts returned: $($response.accounts.Count)"
    $accountId1 = $response.accounts[0].id
    $accountId2 = $response.accounts[1].id
    Write-Host "  Account 1 ID: $accountId1"
    Write-Host "  Account 2 ID: $accountId2"
    Write-Host "  Account 1 Balance: $($response.accounts[0].balance)"
    Write-Host "  Account 2 Balance: $($response.accounts[1].balance)"
} catch {
    Write-Host "[FAIL] Failed: $($_.Exception.Message)"
    Stop-Process -Id $apiProcess.Id -Force
    exit 1
}
Write-Host ""

# Test 2: Deposit
Write-Host "[4/6] Testing POST /api/accounts/deposit..."
try {
    $depositBody = @{
        accountId = $accountId1
        amount = 100.50
    } | ConvertTo-Json

    $response = Invoke-RestMethod -Uri "http://localhost:5037/api/accounts/deposit" `
        -Method Post `
        -ContentType "application/json" `
        -Body $depositBody `
        -Headers @{"X-Idempotency-Key" = [guid]::NewGuid().ToString()} `
        -ErrorAction Stop

    Write-Host "[OK] Status: 200 OK"
    Write-Host "  New Balance: $($response.newBalance)"
} catch {
    Write-Host "[FAIL] Failed: $($_.Exception.Message)"
}
Write-Host ""

# Test 3: Withdraw
Write-Host "[5/6] Testing POST /api/accounts/withdraw..."
try {
    $withdrawBody = @{
        accountId = $accountId1
        amount = 50.25
    } | ConvertTo-Json

    $response = Invoke-RestMethod -Uri "http://localhost:5037/api/accounts/withdraw" `
        -Method Post `
        -ContentType "application/json" `
        -Body $withdrawBody `
        -Headers @{"X-Idempotency-Key" = [guid]::NewGuid().ToString()} `
        -ErrorAction Stop

    Write-Host "[OK] Status: 200 OK"
    Write-Host "  New Balance: $($response.newBalance)"
} catch {
    Write-Host "[FAIL] Failed: $($_.Exception.Message)"
}
Write-Host ""

# Test 4: Transfer
Write-Host "[6/6] Testing POST /api/accounts/transfer..."
try {
    $transferBody = @{
        sourceAccountId = $accountId1
        targetAccountId = $accountId2
        amount = 250.00
    } | ConvertTo-Json

    $response = Invoke-RestMethod -Uri "http://localhost:5037/api/accounts/transfer" `
        -Method Post `
        -ContentType "application/json" `
        -Body $transferBody `
        -Headers @{"X-Idempotency-Key" = [guid]::NewGuid().ToString()} `
        -ErrorAction Stop

    Write-Host "[OK] Status: 200 OK"
} catch {
    Write-Host "[FAIL] Failed: $($_.Exception.Message)"
}
Write-Host ""

# Final verification
Write-Host "========== FINAL VERIFICATION =========="
try {
    $final = Invoke-RestMethod -Uri "http://localhost:5037/api/accounts/overview" -Method Get
    Write-Host "Account 1 Final Balance: $($final.accounts[0].balance)"
    Write-Host "Account 2 Final Balance: $($final.accounts[1].balance)"
    Write-Host "Account 1 Transactions: $($final.accounts[0].transactions.Count)"
    Write-Host "Account 2 Transactions: $($final.accounts[1].transactions.Count)"
} catch {
    Write-Host "Failed to get final state"
}

Write-Host ""
Write-Host "Stopping API server..."
Stop-Process -Id $apiProcess.Id -Force
Write-Host "[OK] Test complete!"
