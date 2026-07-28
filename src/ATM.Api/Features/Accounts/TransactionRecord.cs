namespace ATM.Api.Features.Accounts;

public class TransactionRecord
{
    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }
    public TransactionType Type { get; private set; }
    public decimal Amount { get; private set; }
    public Guid? SourceAccountId { get; private set; }
    public Guid? TargetAccountId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public DateTime TimestampUtc { get; private set; }

    private TransactionRecord() { }

    private TransactionRecord(
        Guid id,
        Guid accountId,
        TransactionType type,
        decimal amount,
        string description,
        Guid? sourceAccountId = null,
        Guid? targetAccountId = null)
    {
        Id = id;
        AccountId = accountId;
        Type = type;
        Amount = amount;
        Description = description;
        SourceAccountId = sourceAccountId;
        TargetAccountId = targetAccountId;
        TimestampUtc = DateTime.UtcNow;
    }

    public static TransactionRecord Create(
        Guid accountId,
        TransactionType type,
        decimal amount,
        string description,
        Guid? sourceAccountId = null,
        Guid? targetAccountId = null)
    {
        if (amount <= 0)
            throw new ArgumentException("Transaction amount must be greater than 0", nameof(amount));

        return new TransactionRecord(
            Guid.NewGuid(),
            accountId,
            type,
            amount,
            description,
            sourceAccountId,
            targetAccountId);
    }
}

public enum TransactionType
{
    Deposit = 1,
    Withdrawal = 2,
    TransferIn = 3,
    TransferOut = 4
}
