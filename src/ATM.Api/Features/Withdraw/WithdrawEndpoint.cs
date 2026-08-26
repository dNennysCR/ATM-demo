namespace ATM.Api.Features.Withdraw;

using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using ATM.Api.Features.Accounts;
using ATM.Contracts.Constants;
using ATM.Contracts.Dtos;

public class WithdrawEndpoint : Endpoint<WithdrawRequest, WithdrawResponse>
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<WithdrawEndpoint> _logger;

    public WithdrawEndpoint(AppDbContext dbContext, ILogger<WithdrawEndpoint> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public override void Configure()
    {
        Post("/api/accounts/withdraw");
        AllowAnonymous();
        Validator<WithdrawValidator>();
    }

    public override async Task HandleAsync(WithdrawRequest req, CancellationToken ct)
    {
        var account = await _dbContext.Accounts
            .FirstOrDefaultAsync(a => a.Id == req.AccountId, ct);

        if (account is null)
            throw new InvalidOperationException("Account not found");

        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("Withdraw: Account {AccountId} loaded with Version={Version}, Balance=${Balance}",
                account.Id, account.Version, account.Balance);

        using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            account.Withdraw(req.Amount);
            if (_logger.IsEnabled(LogLevel.Information))
                _logger.LogInformation("Withdraw: After withdraw, Version={Version}, Balance=${Balance}",
                    account.Version, account.Balance);

            var record = TransactionRecord.Create(
                account.Id,
                TransactionType.Withdrawal,
                req.Amount,
                "Withdrawal");

            _dbContext.Accounts.Update(account);
            _dbContext.TransactionRecords.Add(record);
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            if (_logger.IsEnabled(LogLevel.Information))
                _logger.LogInformation("Withdraw: Transaction committed successfully, Version={Version}", account.Version);

            await SendOkAsync(new WithdrawResponse(
                account.Id,
                account.AccountNumber,
                account.Balance,
                record.Id),
                cancellation: ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning("Withdraw: Concurrency conflict detected: {Message}", ex.Message);
            await transaction.RollbackAsync(ct);
            throw;
        }
        catch (InvalidOperationException)
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}
