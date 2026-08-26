namespace ATM.Api.Features.Accounts;

public class Account
{
    public Guid Id { get; private set; }
    public AccountType AccountType { get; private set; }
    public string AccountNumber { get; private set; } = string.Empty;
    public decimal Balance { get; private set; }
    public long Version { get; set; } // Concurrency token for SQLite
    public DateTime CreatedAtUtc { get; private set; }

    private Account() { }

    public Account(Guid id, AccountType type, string accountNumber, decimal initialBalance)
    {
        Id = id;
        AccountType = type;
        AccountNumber = accountNumber;
        Balance = initialBalance;
        CreatedAtUtc = DateTime.UtcNow;
        Version = 1;
    }

    public void Deposit(decimal amount)
    {
        if (amount <= 0)
            throw new InvalidOperationException("Deposit amount must be greater than $0.00");

        Balance += amount;
        Version++;
    }

    public void Withdraw(decimal amount)
    {
        if (amount <= 0)
            throw new InvalidOperationException("Withdrawal amount must be greater than $0.00");

        if (Balance < amount)
            throw new InvalidOperationException($"Insufficient funds. Balance: ${Balance}, Requested: ${amount}");

        Balance -= amount;
        Version++;
    }

    public static Account Create(AccountType type, string accountNumber, decimal initialBalance)
    {
        if (string.IsNullOrWhiteSpace(accountNumber))
            throw new ArgumentException("Account number required", nameof(accountNumber));

        if (initialBalance < 0)
            throw new ArgumentException("Initial balance cannot be negative", nameof(initialBalance));

        return new Account(Guid.NewGuid(), type, accountNumber, initialBalance);
    }
}

public enum AccountType
{
    Checking = 1,
    Savings = 2
}
