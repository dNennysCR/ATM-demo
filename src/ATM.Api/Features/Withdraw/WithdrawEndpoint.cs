namespace ATM.Api.Features.Withdraw;

using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using ATM.Api.Features.Accounts;
using ATM.Contracts.Constants;
using ATM.Contracts.Dtos;

public class WithdrawEndpoint : Endpoint<WithdrawRequest, WithdrawResponse>
{
    private readonly AppDbContext _dbContext;

    public WithdrawEndpoint(AppDbContext dbContext) => _dbContext = dbContext;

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

        using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            account.Withdraw(req.Amount);

            var record = TransactionRecord.Create(
                account.Id,
                TransactionType.Withdrawal,
                req.Amount,
                "Withdrawal");

            _dbContext.Accounts.Update(account);
            _dbContext.TransactionRecords.Add(record);
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await SendOkAsync(new WithdrawResponse(
                account.Id,
                account.AccountNumber,
                account.Balance,
                record.Id),
                cancellation: ct);
        }
        catch (DbUpdateConcurrencyException)
        {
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
