---
description: "Build or modify Blazor WebAssembly components, pages, and services for the ATM Demo. Covers form submission, idempotency handling, API integration, and error handling."
name: "blazor-frontend-builder"
---

# Blazor WebAssembly Frontend Builder Guide (ATM Demo)

## Related Skills
- **Testing Patterns:** Refer to `.claude/instructions/testing-patterns.md`
- **Frontend Patterns:** Refer to `.claude/instructions/frontend-development-patterns.md`

---

## Before Starting
1. Identify the feature page: Deposit, Withdraw, Transfer, or Balance
2. Review existing Blazor components in `src/Components/`
3. Understand idempotency: Every POST request needs `X-Idempotency-Key` header
4. Understand error handling: Status codes 400, 404, 409 need specific user messaging
5. Understand form submission: Disable form during submission to prevent duplicates

---

## Step-by-Step Instructions

### Step 0: Blazor Component Structure

```
Pages/
├── Deposit.razor               # Feature page with form
├── Withdraw.razor
├── Transfer.razor
└── Balance.razor

Components/
├── AccountSelect.razor         # Reusable component
├── AmountInput.razor           # Reusable component
├── TransactionHistory.razor    # Display history
└── ErrorAlert.razor            # Error message display

Services/
├── IAccountService.cs          # API wrapper interface
└── AccountService.cs           # HTTP client implementation
```

---

## Step 1: Create Request/Response DTOs

Create `Models/DepositRequest.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace AtmDemo.Models;

public class DepositRequest
{
    [Required(ErrorMessage = "Account ID is required")]
    public Guid AccountId { get; set; }

    [Required(ErrorMessage = "Amount is required")]
    [Range(0.01, 100000, ErrorMessage = "Amount must be between 0.01 and 100,000")]
    public decimal Amount { get; set; }
}

public class DepositResponse
{
    public bool Success { get; set; }
    public decimal NewBalance { get; set; }
    public string? Error { get; set; }
}
```

---

## Step 2: Create Reusable Components

Create `Components/AmountInput.razor`:

```razor
@typeparam TValue

<div class="form-group">
    <label for="@Id" class="form-label">Amount ($):</label>
    <InputNumber @bind-Value="Value" 
                 id="@Id" 
                 class="form-control" 
                 min="0.01" 
                 max="100000" 
                 step="0.01" />
    <ValidationMessage For="@ValidationFor" />
</div>

@code {
    [Parameter]
    public TValue? Value { get; set; }

    [Parameter]
    public EventCallback<TValue> ValueChanged { get; set; }

    [Parameter]
    public string Id { get; set; } = "amount";

    [Parameter]
    public Expression<Func<TValue>>? ValidationFor { get; set; }
}
```

Create `Components/AccountSelect.razor`:

```razor
<div class="form-group">
    <label for="accountId" class="form-label">Account:</label>
    <InputSelect @bind-Value="SelectedAccountId" id="accountId" class="form-select">
        <option value="">-- Select Account --</option>
        @foreach (var account in Accounts)
        {
            <option value="@account.Id">@account.Id</option>
        }
    </InputSelect>
    <ValidationMessage For="@ValidationFor" />
</div>

@code {
    [Parameter]
    public Guid SelectedAccountId { get; set; }

    [Parameter]
    public EventCallback<Guid> SelectedAccountIdChanged { get; set; }

    [Parameter]
    public List<AccountDto> Accounts { get; set; } = [];

    [Parameter]
    public Expression<Func<Guid>>? ValidationFor { get; set; }
}
```

Create `Components/ErrorAlert.razor`:

```razor
@if (!string.IsNullOrEmpty(Message))
{
    <div class="alert alert-@AlertClass alert-dismissible fade show" role="alert">
        @Message
        <button type="button" class="btn-close" @onclick="@Dismiss"></button>
    </div>
}

@code {
    [Parameter]
    public string? Message { get; set; }

    [Parameter]
    public string AlertClass { get; set; } = "danger";

    [Parameter]
    public EventCallback Dismissed { get; set; }

    private async Task Dismiss()
    {
        await Dismissed.InvokeAsync();
    }
}
```

---

## Step 3: Create Feature Page (Deposit Example)

Create `Pages/Deposit.razor`:

```razor
@page "/deposit"
@using AtmDemo.Models
@using AtmDemo.Services
@using System.ComponentModel.DataAnnotations
@inject HttpClient Http
@inject NavigationManager Nav

<PageTitle>Deposit - ATM Demo</PageTitle>

<div class="container mt-5">
    <div class="row">
        <div class="col-md-6">
            <h1>Deposit Funds</h1>

            <EditForm Model="@request" OnValidSubmit="@HandleDepositAsync">
                <DataAnnotationsValidator />
                <ValidationSummary class="text-danger" />

                <AccountSelect @bind-SelectedAccountId="request.AccountId" 
                              Accounts="@accounts" 
                              ValidationFor="@(() => request.AccountId)" />

                <AmountInput @bind-Value="request.Amount" 
                            Id="depositAmount" 
                            ValidationFor="@(() => request.Amount)" />

                <button type="submit" 
                        disabled="@isSubmitting" 
                        class="btn btn-primary w-100">
                    @if (isSubmitting)
                    {
                        <span class="spinner-border spinner-border-sm me-2"></span>
                        Processing...
                    }
                    else
                    {
                        <span>Deposit</span>
                    }
                </button>
            </EditForm>

            <ErrorAlert Message="@errorMessage" 
                       AlertClass="danger" 
                       Dismissed="@ClearError" />

            @if (depositResponse != null && depositResponse.Success)
            {
                <div class="alert alert-success mt-3">
                    <strong>Success!</strong> New balance: <strong>$@depositResponse.NewBalance.ToString("F2")</strong>
                    <br />
                    <button type="button" class="btn btn-sm btn-outline-success mt-2" @onclick="ResetForm">
                        Make Another Deposit
                    </button>
                </div>
            }
        </div>
    </div>
</div>

@code {
    private DepositRequest request = new();
    private DepositResponse? depositResponse;
    private List<AccountDto> accounts = [];
    private bool isSubmitting = false;
    private string? errorMessage;
    private string idempotencyKey = Guid.NewGuid().ToString();

    protected override async Task OnInitializedAsync()
    {
        try
        {
            accounts = await Http.GetFromJsonAsync<List<AccountDto>>("/api/accounts") ?? [];
        }
        catch (Exception ex)
        {
            errorMessage = $"Failed to load accounts: {ex.Message}";
        }
    }

    private async Task HandleDepositAsync()
    {
        isSubmitting = true;
        errorMessage = null;
        depositResponse = null;

        try
        {
            var httpRequest = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/accounts/{request.AccountId}/deposit"
            )
            {
                Content = JsonContent.Create(request)
            };

            // Add idempotency header (critical for deposit safety)
            httpRequest.Headers.Add("X-Idempotency-Key", idempotencyKey);

            var response = await Http.SendAsync(httpRequest);

            if (response.IsSuccessStatusCode)
            {
                depositResponse = await response.Content.ReadFromJsonAsync<DepositResponse>();
                if (depositResponse?.Success == true)
                {
                    // Generate new idempotency key for next request
                    idempotencyKey = Guid.NewGuid().ToString();
                }
            }
            else
            {
                var content = await response.Content.ReadAsStringAsync();
                errorMessage = response.StatusCode switch
                {
                    System.Net.HttpStatusCode.BadRequest => "Invalid input. Please check the amount.",
                    System.Net.HttpStatusCode.NotFound => "Account not found.",
                    System.Net.HttpStatusCode.Conflict => "Account was modified by another request. Please try again.",
                    _ => $"Error: {response.ReasonPhrase}"
                };
            }
        }
        catch (HttpRequestException ex)
        {
            errorMessage = $"Network error: {ex.Message}";
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error: {ex.Message}";
        }
        finally
        {
            isSubmitting = false;
        }
    }

    private void ResetForm()
    {
        request = new();
        depositResponse = null;
        errorMessage = null;
        idempotencyKey = Guid.NewGuid().ToString();
    }

    private Task ClearError()
    {
        errorMessage = null;
        return Task.CompletedTask;
    }
}
```

---

## Step 4: Create Service Layer

Create `Services/IAccountService.cs`:

```csharp
namespace AtmDemo.Services;

using AtmDemo.Models;

public interface IAccountService
{
    Task<List<AccountDto>> GetAccountsAsync();
    Task<DepositResponse> DepositAsync(Guid accountId, decimal amount, string idempotencyKey);
    Task<WithdrawResponse> WithdrawAsync(Guid accountId, decimal amount, string idempotencyKey);
    Task<BalanceResponse> GetBalanceAsync(Guid accountId);
}
```

Create `Services/AccountService.cs`:

```csharp
namespace AtmDemo.Services;

using System.Net.Http.Json;
using AtmDemo.Models;

public class AccountService : IAccountService
{
    private readonly HttpClient _httpClient;

    public AccountService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<AccountDto>> GetAccountsAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<AccountDto>>("/api/accounts") ?? [];
    }

    public async Task<DepositResponse> DepositAsync(
        Guid accountId,
        decimal amount,
        string idempotencyKey)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/accounts/{accountId}/deposit"
        )
        {
            Content = JsonContent.Create(new DepositRequest { AccountId = accountId, Amount = amount })
        };

        request.Headers.Add("X-Idempotency-Key", idempotencyKey);

        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<DepositResponse>() ??
               new DepositResponse { Success = false };
    }

    public async Task<WithdrawResponse> WithdrawAsync(
        Guid accountId,
        decimal amount,
        string idempotencyKey)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/accounts/{accountId}/withdraw"
        )
        {
            Content = JsonContent.Create(new WithdrawRequest { AccountId = accountId, Amount = amount })
        };

        request.Headers.Add("X-Idempotency-Key", idempotencyKey);

        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<WithdrawResponse>() ??
               new WithdrawResponse { Success = false };
    }

    public async Task<BalanceResponse> GetBalanceAsync(Guid accountId)
    {
        return await _httpClient.GetFromJsonAsync<BalanceResponse>($"/api/accounts/{accountId}/balance") ??
               new BalanceResponse { Balance = 0 };
    }
}
```

---

## Step 5: Register Services in Startup

Edit `Program.cs`:

```csharp
builder.Services.AddScoped(sp =>
    new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

builder.Services.AddScoped<IAccountService, AccountService>();
```

---

## Step 6: Create Balance/History Page

Create `Pages/Balance.razor`:

```razor
@page "/balance"
@using AtmDemo.Models
@using AtmDemo.Services
@inject IAccountService AccountService

<PageTitle>Balance & History - ATM Demo</PageTitle>

<div class="container mt-5">
    <h1>Account Balance</h1>

    @if (isLoading)
    {
        <div class="alert alert-info">Loading...</div>
    }
    else if (balanceResponse != null)
    {
        <div class="card">
            <div class="card-body">
                <h5 class="card-title">Current Balance</h5>
                <p class="display-4 text-success">${@balanceResponse.Balance.ToString("F2")}</p>
            </div>
        </div>

        @if (balanceResponse.History.Count > 0)
        {
            <h3 class="mt-4">Recent Transactions</h3>
            <table class="table table-striped">
                <thead>
                    <tr>
                        <th>Type</th>
                        <th>Amount</th>
                        <th>Timestamp</th>
                    </tr>
                </thead>
                <tbody>
                    @foreach (var tx in balanceResponse.History)
                    {
                        <tr>
                            <td>@tx.Type</td>
                            <td class="@(tx.Type == "Deposit" ? "text-success" : "text-danger")">
                                @(tx.Type == "Deposit" ? "+" : "-")$@tx.Amount.ToString("F2")
                            </td>
                            <td>@tx.Timestamp.ToString("G")</td>
                        </tr>
                    }
                </tbody>
            </table>
        }
        else
        {
            <div class="alert alert-info mt-3">No transactions yet.</div>
        }
    }
    else
    {
        <div class="alert alert-danger">Failed to load balance.</div>
    }
</div>

@code {
    private BalanceResponse? balanceResponse;
    private bool isLoading = true;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            // Get first account (or selected account ID from route)
            var accounts = await AccountService.GetAccountsAsync();
            if (accounts.Count > 0)
            {
                balanceResponse = await AccountService.GetBalanceAsync(accounts[0].Id);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading balance: {ex.Message}");
        }
        finally
        {
            isLoading = false;
        }
    }
}
```

---

## Key Patterns for ATM Demo (Blazor)

### Idempotency
- **Every POST request** must include `X-Idempotency-Key` header
- **Generate** new key on successful submission
- **Don't change** key during form submission (user clicks submit multiple times)
- **Reset** key for new transaction

### Error Handling
- **400 Bad Request** → "Invalid input. Please check the amount."
- **404 Not Found** → "Account not found."
- **409 Conflict** → "Account was modified. Please try again."
- **Other errors** → Show generic message with details

### Form Submission
1. User enters data → `EditForm` validates
2. Click submit → Disable form + show loading spinner
3. Send POST with `X-Idempotency-Key` header
4. Receive response → Enable form
5. If success → Show success message + reset form
6. If error → Show error message + keep form data

---

## Do Not

- ❌ Do NOT submit form without idempotency key on POST requests
- ❌ Do NOT reuse same idempotency key for different requests
- ❌ Do NOT allow form submission while `isSubmitting = true`
- ❌ Do NOT expose raw HTTP status codes to users ("Status 409")
- ❌ Do NOT hardcode API endpoints in components
- ❌ Do NOT use `.Result` or `.Wait()` on async calls
- ❌ Do NOT store sensitive data in component fields (account passwords, etc.)
- ❌ Do NOT make API calls in markup, only in `@code` block

---

## Example Workflow: Creating Withdraw Page

1. **Create DTOs** – `WithdrawRequest`, `WithdrawResponse` (see Step 1)
2. **Create service method** – `WithdrawAsync()` in `AccountService` (see Step 4)
3. **Create .razor page** – Mirror Deposit.razor structure
   - Use `EditForm` + `DataAnnotationsValidator`
   - Generate idempotency key on init
   - POST to `/api/accounts/{id}/withdraw` with header
   - Handle 400, 404, 409 status codes
   - Display success/error messages
4. **Register in startup** – Already done if following Step 5
5. **Add route to layout** – Include in navbar navigation
6. **Test** – Verify idempotency, error handling, form state
