namespace ATM.Contracts.Dtos;

public record AccountDto(
    Guid Id,
    string AccountType,
    string AccountNumber,
    decimal Balance,
    TransactionDto[] Transactions);
