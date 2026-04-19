using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using LoanDefaultSystem.Models;

namespace LoanDefaultSystem.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Prediction> Predictions { get; set; }
        public DbSet<CreditHistory> CreditHistories { get; set; }
        public DbSet<BankCustomer> BankCustomers { get; set; }
        public DbSet<BankRate> BankRates { get; set; }
        public DbSet<LoanApplicationRequest> LoanApplicationRequests { get; set; }
        public DbSet<CustomerMessage> CustomerMessages { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Fix decimal properties
            builder.Entity<BankCustomer>(entity =>
            {
                entity.Property(e => e.AnnualIncome).HasPrecision(18, 2);
                entity.Property(e => e.TotalOutstandingAmount).HasPrecision(18, 2);
            });

            builder.Entity<BankRate>(entity =>
            {
                entity.Property(e => e.InterestRate).HasPrecision(18, 2);
                entity.Property(e => e.SeniorCitizenRate).HasPrecision(18, 2);
            });

            builder.Entity<CreditHistory>(entity =>
            {
                entity.Property(e => e.TotalOutstandingAmount).HasPrecision(18, 2);
                entity.Property(e => e.TotalSanctionedAmount).HasPrecision(18, 2);
            });

            builder.Entity<LoanApplicationRequest>(entity =>
            {
                entity.Property(e => e.LoanAmount).HasPrecision(18, 2);
                entity.Property(e => e.MonthlyEMI).HasPrecision(18, 2);
                entity.Property(e => e.SuggestedInterestRate).HasPrecision(18, 2);
            });

            builder.Entity<Prediction>()
                .HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}