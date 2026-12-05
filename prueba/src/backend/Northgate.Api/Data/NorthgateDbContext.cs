using Microsoft.EntityFrameworkCore;
using Northgate.Domain;

namespace Northgate.Api.Data;

public class NorthgateDbContext(DbContextOptions<NorthgateDbContext> options) : DbContext(options)
{
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<PolicyVersion> PolicyVersions => Set<PolicyVersion>();
    public DbSet<PremiumMovement> PremiumMovements => Set<PremiumMovement>();
    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Quote>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.QuoteNumber).IsUnique();
            e.Property(x => x.BusinessName).HasMaxLength(200).IsRequired();
            e.Property(x => x.InsuredValue).HasPrecision(18, 2);
            e.Property(x => x.AnnualPremium).HasPrecision(18, 2);
        });

        modelBuilder.Entity<Policy>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.PolicyNumber).IsUnique();
            e.HasIndex(x => x.QuoteId).IsUnique();
            e.Property(x => x.BusinessName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CurrentInsuredValue).HasPrecision(18, 2);
            e.Property(x => x.PremiumInForce).HasPrecision(18, 2);
            e.HasMany(x => x.Versions).WithOne(x => x.Policy!).HasForeignKey(x => x.PolicyId);
            e.HasMany(x => x.PremiumMovements).WithOne(x => x.Policy!).HasForeignKey(x => x.PolicyId);
        });

        modelBuilder.Entity<PolicyVersion>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.InsuredValue).HasPrecision(18, 2);
            e.Property(x => x.AnnualPremium).HasPrecision(18, 2);
            e.Property(x => x.CreatedBy).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<PremiumMovement>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.Property(x => x.CreatedBy).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<NumberSequence>(e =>
        {
            e.HasKey(x => x.Name);
            e.Property(x => x.Name).HasMaxLength(50);
        });
    }
}
