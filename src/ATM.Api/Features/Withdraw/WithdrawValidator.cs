namespace ATM.Api.Features.Withdraw;

using FluentValidation;
using ATM.Contracts.Dtos;

public class WithdrawValidator : AbstractValidator<WithdrawRequest>
{
    public WithdrawValidator()
    {
        RuleFor(x => x.AccountId)
            .NotEmpty().WithMessage("AccountId is required");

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
