---
description: "Use when: implementing Blazor WebAssembly components, pages, and services in the ATM Demo. Enforces conventions for component architecture, idempotency handling, form submission, and API integration."
globs: "src/**/*.razor"
---

# ATM Demo Frontend Development Patterns

This document establishes frontend-specific coding conventions and architectural patterns for the Blazor WebAssembly UI.

## 1. Blazor Component Architecture

### 1.1 Component Organization
- File structure mirrors features: `Pages/Deposit.razor`, `Pages/Withdraw.razor`, `Pages/Transfer.razor`, `Pages/Balance.razor`
- Each page component handles HTTP requests and state management
- Reusable components in `Components/` folder (e.g., `AccountSelect.razor`, `AmountInput.razor`)
- Use `@page` directive for routing
- Components have `.cs` code-behind for logic (optional, can be inline)

```
Pages/
├── Deposit.razor
├── Withdraw.razor
├── Transfer.razor
├── Balance.razor
└── Index.razor

Components/
├── AccountSelect.razor
├── AmountInput.razor
├── TransactionHistory.razor
└── ErrorAlert.razor
```

### 1.2 Component Structure
```razor
@page "/deposit"
@using AtmDemo.Services
@using System.ComponentModel.DataAnnotations
@inject HttpClient Http
@inject NavigationManager Nav

<PageTitle>Deposit - ATM Demo</PageTitle>

<div class="container">
    <h1>Deposit Funds</h1>
    
    <EditForm Model="@request" OnValidSubmit="@HandleDepositAsync">
        <DataAnnotationsValidator />
        <ValidationSummary />

        <div class="form-group">
            <label for="accountId">Account ID:</label>
            <InputSelect @bind-Value="request.AccountId" id="accountId" class="form-control">
                <option value="">-- Select Account --</option>
                @foreach (var account in accounts)
                {
                    <option value="@account.Id">@account.Id</option>
                }
            </InputSelect>
            <ValidationMessage For="@(() => request.AccountId)" />
        </div>

        <div class="form-group">
            <label for="amount">Amount ($):</label>
            <InputNumber @bind-Value="request.Amount" id="amount" class="form-control" />
            <ValidationMessage For="@(() => request.Amount)" />
        </div>

        <button type="submit" disabled="@isSubmitting" class="btn btn-primary">
            @if (isSubmitting)
            {
                <span>Processing...</span>
            }
            else
            {
                <span>Deposit</span>
            }
        </button>
    </EditForm>

    @if (!string.IsNullOrEmpty(errorMessage))
    {
        <div class="alert alert-danger mt-3">@errorMessage</div>
    }

    @if (depositResponse != null)
    {
        <div class="alert alert-success mt-3">
            Deposit successful! New balance: $@depositResponse.NewBalance
        </div>
    }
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
            var request = new HttpRequestMessage(HttpMethod.Post, $"/api/accounts/{this.request.AccountId}/deposit")
            {
                Content = JsonContent.Create(this.request)
            };

            // Add idempotency header
            request.Headers.Add("X-Idempotency-Key", idempotencyKey);

            var response = await Http.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                depositResponse = await response.Content.ReadFromJsonAsync<DepositResponse>();
                this.request = new(); // Reset form
            }
            else if (response.StatusCode == System.Net.HttpStatusCode.BadRequest)
            {
                errorMessage = "Invalid input. Please check your entries.";
            }
            else if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                errorMessage = "Account not found.";
            }
            else if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                errorMessage = "Account was modified by another request. Please retry.";
            }
            else
            {
                errorMessage = "An unexpected error occurred.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Error: {ex.Message}";
        }
        finally
        {
            isSubmitting = false;
        }
    }
}
```

## 2. Idempotency Handling

### 2.1 Idempotency Key Generation
- Generate unique `idempotencyKey` (UUID v4) per form instance
- Regenerate on page load or explicit "New Request"
- Include in `X-Idempotency-Key` header for all POST/PATCH requests

```csharp
// In component code-behind
private string idempotencyKey = Guid.NewGuid().ToString();

private async Task HandleDepositAsync()
{
    var request = new HttpRequestMessage(HttpMethod.Post, "/api/accounts/{id}/deposit");
    request.Headers.Add("X-Idempotency-Key", idempotencyKey);
    var response = await Http.SendAsync(request);
    // Handle response
}
```

### 2.2 Idempotency Key Reset
Reset idempotency key when:
- User starts a new transaction
- User navigates away from page
- Submit error (user explicitly retries with "Try Again")

```csharp
private void ResetForm()
{
    request = new();
    idempotencyKey = Guid.NewGuid().ToString();
    errorMessage = null;
    depositResponse = null;
}
```

## 3. Form Submission & Validation

### 3.1 EditForm + DataAnnotationsValidator
- Use Blazor's built-in `EditForm` component with `DataAnnotationsValidator`
- Request DTOs include validation attributes: [Required], [Range], etc.
- Display validation errors with `ValidationMessage` and `ValidationSummary`

```csharp
public class DepositRequest
{
    [Required(ErrorMessage = "Account ID is required")]
    public Guid AccountId { get; set; }

    [Required(ErrorMessage = "Amount is required")]
    [Range(0.01, 100000, ErrorMessage = "Amount must be between 0.01 and 100,000")]
    public decimal Amount { get; set; }
}
```

### 3.2 Form Submission Flow
1. User enters data
2. Click submit button
3. `EditForm` validates using DataAnnotationsValidator
4. If valid: Call `OnValidSubmit` handler
5. Disable form during submission (show loading state)
6. Send request with idempotency header
7. Handle response (success/error)
8. Re-enable form

```csharp
private bool isSubmitting = false;

private async Task HandleDepositAsync()
{
    isSubmitting = true;
    try
    {
        // Send request
    }
    finally
    {
        isSubmitting = false;
    }
}
```

## 4. HTTP Client Integration

### 4.1 Injecting HttpClient
```csharp
@inject HttpClient Http
```

### 4.2 Sending Requests with Headers
```csharp
// POST with custom header
var request = new HttpRequestMessage(HttpMethod.Post, "/api/accounts/{id}/deposit")
{
    Content = JsonContent.Create(depositRequest)
};
request.Headers.Add("X-Idempotency-Key", idempotencyKey);
var response = await Http.SendAsync(request);

// GET
var accounts = await Http.GetFromJsonAsync<List<AccountDto>>("/api/accounts");

// Handle response
if (response.IsSuccessStatusCode)
{
    var result = await response.Content.ReadFromJsonAsync<DepositResponse>();
}
```

### 4.3 Error Handling
```csharp
try
{
    var response = await Http.SendAsync(request);
    
    if (response.IsSuccessStatusCode)
    {
        // Success
    }
    else if (response.StatusCode == System.Net.HttpStatusCode.BadRequest)
    {
        errorMessage = "Invalid input";
    }
    else if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
    {
        errorMessage = "Concurrency error. Please retry.";
    }
    else
    {
        errorMessage = "An error occurred";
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
```

## 5. State Management

### 5.1 Component-Level State
Use private fields for component state:

```csharp
private DepositRequest request = new();
private DepositResponse? depositResponse;
private List<AccountDto> accounts = [];
private bool isSubmitting = false;
private string? errorMessage;
```

### 5.2 Loading Data on Component Init
```csharp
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
```

## 6. Reusable Components

### 6.1 AmountInput Component
```razor
@* Components/AmountInput.razor *@
@typeparam TValue

<div class="form-group">
    <label for="@Id">Amount ($):</label>
    <InputNumber @bind-Value="Value" id="@Id" class="form-control" min="0.01" max="100000" />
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

### 6.2 Using Reusable Component
```razor
<AmountInput @bind-Value="request.Amount" Id="depositAmount" ValidationFor="@(() => request.Amount)" />
```

## 7. Display Data (Transaction History)

### 7.1 Balance & History Page
```razor
@page "/balance"
@using AtmDemo.Services

<PageTitle>Account Balance & History - ATM Demo</PageTitle>

<div class="container">
    <h1>Account Balance</h1>
    
    <div class="alert alert-info">
        <h4>Current Balance</h4>
        <p class="display-4">$@currentBalance</p>
    </div>

    <h3>Recent Transactions</h3>
    <table class="table table-striped">
        <thead>
            <tr>
                <th>Type</th>
                <th>Amount</th>
                <th>Timestamp</th>
            </tr>
        </thead>
        <tbody>
            @foreach (var transaction in transactionHistory)
            {
                <tr>
                    <td>@transaction.Type</td>
                    <td>$@transaction.Amount</td>
                    <td>@transaction.Timestamp.ToString("G")</td>
                </tr>
            }
        </tbody>
    </table>
</div>

@code {
    private decimal currentBalance = 0;
    private List<TransactionDto> transactionHistory = [];

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var response = await Http.GetFromJsonAsync<BalanceResponse>("/api/accounts/{id}/balance");
            currentBalance = response?.Balance ?? 0;
            transactionHistory = response?.History ?? [];
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading balance: {ex.Message}");
        }
    }
}
```

## 8. Layout & Navigation

### 8.1 MainLayout.razor
```razor
@inherits LayoutComponentBase

<div class="navbar navbar-expand-lg navbar-light bg-light">
    <div class="container">
        <a class="navbar-brand" href="/">ATM Demo</a>
        <div class="navbar-nav">
            <NavLink class="nav-link" href="/deposit">Deposit</NavLink>
            <NavLink class="nav-link" href="/withdraw">Withdraw</NavLink>
            <NavLink class="nav-link" href="/transfer">Transfer</NavLink>
            <NavLink class="nav-link" href="/balance">Balance</NavLink>
        </div>
    </div>
</div>

<div class="container mt-4">
    @Body
</div>
```

## 9. Common Patterns to Avoid

❌ **Don't Do This:**
- Making multiple HTTP requests without awaiting – Always await async calls
- Forgetting idempotency headers on POST/PATCH – Every state-changing request needs X-Idempotency-Key
- Not disabling form during submission – User might submit duplicate requests
- Hardcoding API URLs in components – Use dependency injection or configuration
- Not handling 409 Conflict responses – Concurrency errors need specific handling
- Exposing raw exception messages to users – Provide user-friendly error messages
- Not validating before submission – Always use DataAnnotationsValidator
- Missing null checks on API responses – Always check for null before using

## 10. Example Workflow: Creating a New Transaction Page

1. **Define Request DTO** with validation attributes
2. **Define Response DTO**
3. **Create .razor page** with `@page` directive
4. **Add EditForm** with DataAnnotationsValidator
5. **Generate idempotency key** in component init
6. **Handle submission** – Send with X-Idempotency-Key header
7. **Display results** – Show success/error messages
8. **Test** – Verify form validation, error handling, idempotency
