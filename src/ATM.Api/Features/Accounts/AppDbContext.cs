namespace ATM.Api.Features.Accounts;

using Microsoft.EntityFrameworkCore;

public class AppDbContext : DbContext
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<TransactionRecord> TransactionRecords => Set<TransactionRecord>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Account configuration
        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.AccountNumber)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(e => e.Balance)
                .HasColumnType("DECIMAL(18,2)")
                .IsRequired();

            entity.Property(e => e.Version)
                .IsConcurrencyToken();

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.AccountNumber)
                .IsUnique();
        });

        // TransactionRecord configuration (immutable ledger)
        modelBuilder.Entity<TransactionRecord>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.AccountId)
                .IsRequired();

            entity.Property(e => e.Amount)
                .HasColumnType("DECIMAL(18,2)")
                .IsRequired();

            entity.Property(e => e.Description)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(e => e.TimestampUtc)
                .IsRequired();
        });
    }
}
