namespace ATM.Api.Features.Accounts;

using Microsoft.EntityFrameworkCore;

public static class DbSeeder
{
    public static async Task SeedInitialDataAsync(
        this AppDbContext context,
        CancellationToken ct = default)
    {
        // Only seed if empty (idempotent)
        if (await context.Accounts.AnyAsync(ct))
            return;

        var checkingAccount = Account.Create(
            AccountType.Checking,
            "ACC-00001",
            1000.00m);

        var savingsAccount = Account.Create(
            AccountType.Savings,
            "ACC-00002",
            5000.00m);

        context.Accounts.AddRange(checkingAccount, savingsAccount);
        await context.SaveChangesAsync(ct);
    }
}
