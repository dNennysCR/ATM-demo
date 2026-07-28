namespace ATM.Api.Features.GetOverview;

using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using ATM.Api.Features.Accounts;
using ATM.Contracts.Dtos;

public class GetOverviewEndpoint : EndpointWithoutRequest<AccountOverviewResponse>
{
    private readonly AppDbContext _dbContext;

    public GetOverviewEndpoint(AppDbContext dbContext) => _dbContext = dbContext;

    public override void Configure()
    {
        Get("/api/accounts/overview");
        AllowAnonymous();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var accounts = await _dbContext.Accounts
            .AsNoTracking()
            .ToListAsync(ct);

        var accountDtos = accounts.Select(account =>
        {
            var transactions = _dbContext.TransactionRecords
                .AsNoTracking()
                .Where(t => t.AccountId == account.Id)
                .OrderByDescending(t => t.TimestampUtc)
                .Take(10)
                .Select(t => new TransactionDto(
                    t.Id,
                    t.Type.ToString(),
                    t.Amount,
                    t.Description,
                    t.SourceAccountId,
                    t.TargetAccountId,
                    t.TimestampUtc))
                .ToArray();

            return new AccountDto(
                account.Id,
                account.AccountType.ToString(),
                account.AccountNumber,
                account.Balance,
                transactions);
        }).ToArray();

        await SendOkAsync(new AccountOverviewResponse(accountDtos), cancellation: ct);
    }
}
