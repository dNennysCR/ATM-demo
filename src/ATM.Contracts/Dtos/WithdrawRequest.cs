namespace ATM.Contracts.Dtos;

public record WithdrawRequest(Guid AccountId, decimal Amount);
