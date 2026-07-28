namespace ATM.Contracts.Dtos;

public record TransferResponse(
    Guid TransferId,
    Guid SourceAccountId,
    decimal SourceNewBalance,
    Guid TargetAccountId,
    decimal TargetNewBalance,
    decimal Amount);
