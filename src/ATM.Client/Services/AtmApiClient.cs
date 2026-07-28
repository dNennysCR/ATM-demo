namespace ATM.Client.Services;

using System.Net.Http.Json;
using System.Text.Json;
using ATM.Contracts.Dtos;

public class AtmApiClient
{
    private readonly HttpClient _httpClient;

    public AtmApiClient(HttpClient httpClient) => _httpClient = httpClient;

    private async Task<T?> ReadResponseAsync<T>(HttpResponseMessage response, CancellationToken ct)
        where T : class
    {
        var json = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrEmpty(json))
            return null;
        return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    private async Task HandleErrorResponse(HttpResponseMessage response, string operationName, CancellationToken ct)
    {
        var json = await response.Content.ReadAsStringAsync(ct);
        var errorDetail = "Unknown error";

        try
        {
            var errorObj = JsonSerializer.Deserialize<JsonElement>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (errorObj.TryGetProperty("detail", out var detail))
                errorDetail = detail.GetString() ?? "Unknown error";
        }
        catch { }

        throw new InvalidOperationException($"{operationName} failed: {errorDetail}");
    }

    public async Task<DepositResponse?> DepositAsync(
        Guid accountId, decimal amount, CancellationToken ct = default)
    {
        var request = new DepositRequest(accountId, amount);
        var idempotencyKey = Guid.NewGuid().ToString();

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/accounts/deposit")
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Add("X-Idempotency-Key", idempotencyKey);

        var response = await _httpClient.SendAsync(httpRequest, ct);

        if (!response.IsSuccessStatusCode)
            await HandleErrorResponse(response, "Deposit", ct);

        return await ReadResponseAsync<DepositResponse>(response, ct);
    }

    public async Task<WithdrawResponse?> WithdrawAsync(
        Guid accountId, decimal amount, CancellationToken ct = default)
    {
        var request = new WithdrawRequest(accountId, amount);
        var idempotencyKey = Guid.NewGuid().ToString();

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/accounts/withdraw")
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Add("X-Idempotency-Key", idempotencyKey);

        var response = await _httpClient.SendAsync(httpRequest, ct);

        if (!response.IsSuccessStatusCode)
            await HandleErrorResponse(response, "Withdraw", ct);

        return await ReadResponseAsync<WithdrawResponse>(response, ct);
    }

    public async Task<TransferResponse?> TransferAsync(
        Guid sourceAccountId, Guid targetAccountId, decimal amount, CancellationToken ct = default)
    {
        var request = new TransferRequest(sourceAccountId, targetAccountId, amount);
        var idempotencyKey = Guid.NewGuid().ToString();

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/accounts/transfer")
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Add("X-Idempotency-Key", idempotencyKey);

        var response = await _httpClient.SendAsync(httpRequest, ct);

        if (!response.IsSuccessStatusCode)
            await HandleErrorResponse(response, "Transfer", ct);

        return await ReadResponseAsync<TransferResponse>(response, ct);
    }

    public async Task<AccountOverviewResponse?> GetOverviewAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync("/api/accounts/overview", cancellationToken: ct);

        if (!response.IsSuccessStatusCode)
            await HandleErrorResponse(response, "Get Overview", ct);

        return await ReadResponseAsync<AccountOverviewResponse>(response, ct);
    }
}
