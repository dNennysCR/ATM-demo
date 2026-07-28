namespace ATM.Api.Features.Health;

using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using ATM.Api.Features.Accounts;

public class HealthEndpoint : EndpointWithoutRequest<HealthResponse>
{
    private readonly AppDbContext _dbContext;

    public HealthEndpoint(AppDbContext dbContext) => _dbContext = dbContext;

    public override void Configure()
    {
        Get("/health");
        AllowAnonymous();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        try
        {
            // Check database connectivity
            var accountCount = await _dbContext.Accounts.AsNoTracking().CountAsync(ct);

            var response = new HealthResponse
            {
                Status = "healthy",
                Timestamp = DateTime.UtcNow,
                Database = "connected",
                AccountsCount = accountCount
            };

            await SendOkAsync(response, cancellation: ct);
        }
        catch (Exception ex)
        {
            var response = new HealthResponse
            {
                Status = "unhealthy",
                Timestamp = DateTime.UtcNow,
                Database = $"error: {ex.Message}",
                AccountsCount = 0
            };

            await SendAsync(response, 503, cancellation: ct);
        }
    }
}

public class HealthResponse
{
    public string Status { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string Database { get; set; } = string.Empty;
    public int AccountsCount { get; set; }
}
