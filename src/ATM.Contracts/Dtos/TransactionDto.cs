namespace ATM.Contracts.Dtos;

public record TransactionDto(
    Guid Id,
    string Type,
    decimal Amount,
    string Description,
    Guid? SourceAccountId,
    Guid? TargetAccountId,
    DateTime TimestampUtc);
