namespace ATM.Contracts.Dtos;

public record DepositRequest(Guid AccountId, decimal Amount);
