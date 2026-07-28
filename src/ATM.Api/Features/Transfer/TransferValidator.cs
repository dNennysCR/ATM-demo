namespace ATM.Api.Features.Transfer;

using FluentValidation;
using ATM.Contracts.Dtos;

public class TransferValidator : AbstractValidator<TransferRequest>
{
    public TransferValidator()
    {
        RuleFor(x => x.SourceAccountId)
            .NotEmpty().WithMessage("SourceAccountId is required");

        RuleFor(x => x.TargetAccountId)
            .NotEmpty().WithMessage("TargetAccountId is required");

        RuleFor(x => x)
            .Must(x => x.SourceAccountId != x.TargetAccountId)
            .WithMessage("SourceAccountId and TargetAccountId must be different")
            .WithName("AccountIds");

        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("Amount must be greater than $0.00")
            .Must(HasMaxTwoDecimals).WithMessage("Amount must have a maximum of 2 decimal places");
    }

    private static bool HasMaxTwoDecimals(decimal value)
    {
        var decimalPlaces = BitConverter.GetBytes(decimal.GetBits(value)[3])[2];
        return decimalPlaces <= 2;
    }
}
