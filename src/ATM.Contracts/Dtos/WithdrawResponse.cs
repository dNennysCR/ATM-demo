namespace ATM.Contracts.Dtos;

public record WithdrawResponse(
    Guid AccountId,
    string AccountNumber,
    decimal NewBalance,
    Guid TransactionId);
