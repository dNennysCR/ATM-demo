namespace ATM.Api.Features.Deposit;

using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using ATM.Api.Features.Accounts;
using ATM.Contracts.Constants;
using ATM.Contracts.Dtos;

public class DepositEndpoint : Endpoint<DepositRequest, DepositResponse>
{
    private readonly AppDbContext _dbContext;

    public DepositEndpoint(AppDbContext dbContext) => _dbContext = dbContext;

    public override void Configure()
    {
        Post("/api/accounts/deposit");
        AllowAnonymous();
        Validator<DepositValidator>();
    }

    public override async Task HandleAsync(DepositRequest req, CancellationToken ct)
    {
        var account = await _dbContext.Accounts
            .FirstOrDefaultAsync(a => a.Id == req.AccountId, ct);

        if (account is null)
            throw new InvalidOperationException("Account not found");

        using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            account.Deposit(req.Amount);

            var record = TransactionRecord.Create(
                account.Id,
                TransactionType.Deposit,
                req.Amount,
                "Deposit");

            _dbContext.Accounts.Update(account);
            _dbContext.TransactionRecords.Add(record);
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await SendOkAsync(new DepositResponse(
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
