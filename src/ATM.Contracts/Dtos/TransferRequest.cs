namespace ATM.Contracts.Dtos;

public record TransferRequest(Guid SourceAccountId, Guid TargetAccountId, decimal Amount);
