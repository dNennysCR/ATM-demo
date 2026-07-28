namespace ATM.Contracts.Dtos;

public record DepositResponse(
    Guid AccountId,
    string AccountNumber,
    decimal NewBalance,
    Guid TransactionId);
