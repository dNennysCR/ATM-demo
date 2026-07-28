namespace ATM.Contracts.Constants;

public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string AccountNotFound = "ACCOUNT_NOT_FOUND";
    public const string InsufficientFunds = "INSUFFICIENT_FUNDS";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string SameAccountTransfer = "SAME_ACCOUNT_TRANSFER";
    public const string InternalError = "INTERNAL_ERROR";
}
