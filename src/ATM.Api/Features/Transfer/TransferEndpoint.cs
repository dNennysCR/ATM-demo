namespace ATM.Api.Features.Transfer;

using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using ATM.Api.Features.Accounts;
using ATM.Contracts.Constants;
using ATM.Contracts.Dtos;

public class TransferEndpoint : Endpoint<TransferRequest, TransferResponse>
{
    private readonly AppDbContext _dbContext;

    public TransferEndpoint(AppDbContext dbContext) => _dbContext = dbContext;

    public override void Configure()
    {
        Post("/api/accounts/transfer");
        AllowAnonymous();
        Validator<TransferValidator>();
    }

    public override async Task HandleAsync(TransferRequest req, CancellationToken ct)
    {
        var sourceAccount = await _dbContext.Accounts
            .FirstOrDefaultAsync(a => a.Id == req.SourceAccountId, ct);

        if (sourceAccount is null)
            throw new InvalidOperationException("Source account not found");

        var targetAccount = await _dbContext.Accounts
            .FirstOrDefaultAsync(a => a.Id == req.TargetAccountId, ct);

        if (targetAccount is null)
            throw new InvalidOperationException("Target account not found");

        using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            sourceAccount.Withdraw(req.Amount);
            targetAccount.Deposit(req.Amount);

            var transferId = Guid.NewGuid();
            var sourceRecord = TransactionRecord.Create(
                sourceAccount.Id,
                TransactionType.TransferOut,
                req.Amount,
                "Transfer out",
                targetAccountId: targetAccount.Id);

            var targetRecord = TransactionRecord.Create(
                targetAccount.Id,
                TransactionType.TransferIn,
                req.Amount,
                "Transfer in",
                sourceAccountId: sourceAccount.Id);

            _dbContext.Accounts.Update(sourceAccount);
            _dbContext.Accounts.Update(targetAccount);
            _dbContext.TransactionRecords.Add(sourceRecord);
            _dbContext.TransactionRecords.Add(targetRecord);
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await SendOkAsync(new TransferResponse(
                transferId,
                sourceAccount.Id,
                sourceAccount.Balance,
                targetAccount.Id,
                targetAccount.Balance,
                req.Amount),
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
