using Microsoft.EntityFrameworkCore;
using StockSimulator.Domain;

namespace StockSimulator.Database;

public class TradingDbContext : DbContext
{
    public TradingDbContext(DbContextOptions<TradingDbContext> options) : base(options)
    {
    }

    public DbSet<UserAccount> Users { get; set; }
    public DbSet<PortfolioAccount> Portfolios { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<Execution> Executions { get; set; }
    public DbSet<Position> Positions { get; set; }
    public DbSet<PortfolioSnapshot> PortfolioSnapshots { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // user config 
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).HasMaxLength(256);
        });

        // portfolio config 
        modelBuilder.Entity<PortfolioAccount>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(128);
            entity.HasOne<UserAccount>()
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // order config
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.PortfolioId).IsRequired();
            entity.HasOne<PortfolioAccount>()
                  .WithMany()
                  .HasForeignKey(e => e.PortfolioId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Side).HasConversion<string>();
            entity.Property(e => e.Type).HasConversion<string>();
            entity.Property(e => e.TimeInForce).HasConversion<string>();
            entity.Property(e => e.Status).HasConversion<string>();
            entity.Property(e => e.Quantity).HasPrecision(18, 8);
            entity.Property(e => e.LimitPrice).HasPrecision(18, 8);
            entity.Property(e => e.StopPrice).HasPrecision(18, 8);
            entity.Property(e => e.FilledQuantity).HasPrecision(18, 8);
            entity.Property(e => e.AvgFillPrice).HasPrecision(18, 8);
        });

        // execution config
        modelBuilder.Entity<Execution>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.PortfolioId).IsRequired();
            entity.HasOne<PortfolioAccount>()
                  .WithMany()
                  .HasForeignKey(e => e.PortfolioId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Price).HasPrecision(18, 8);
            entity.Property(e => e.Quantity).HasPrecision(18, 8);
        });

        // position configuration
        modelBuilder.Entity<Position>(entity =>
        {
            entity.HasKey(e => new { e.PortfolioId, e.Symbol });
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
            entity.HasOne<PortfolioAccount>()
                  .WithMany()
                  .HasForeignKey(e => e.PortfolioId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Quantity).HasPrecision(18, 8);
            entity.Property(e => e.AveragePrice).HasPrecision(18, 8);
            entity.Property(e => e.BorrowedAmount).HasPrecision(18, 8);
            entity.Property(e => e.AccruedInterest).HasPrecision(18, 8);
            entity.Property(e => e.LastInterestCalculation).IsRequired();
            entity.Property(e => e.AccruedShortBorrowFees).HasPrecision(18, 8);
            entity.Property(e => e.LastShortBorrowCalculation).IsRequired();
        });

        // portfolio snapshot configuration
        modelBuilder.Entity<PortfolioSnapshot>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.PortfolioId).IsRequired();
            entity.HasOne<PortfolioAccount>()
                  .WithMany()
                  .HasForeignKey(e => e.PortfolioId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Cash).HasPrecision(18, 8);
            entity.Property(e => e.BorrowedCash).HasPrecision(18, 8);
            entity.Property(e => e.ShortProceeds).HasPrecision(18, 8);
        });
    }
}

