using System;
using System.ComponentModel.DataAnnotations;

namespace LoanDefaultSystem.Models
{
    public class CreditHistory
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = "";

        [Required]
        public string CustomerEmail { get; set; } = "";

        [Required]
        public string CustomerFullName { get; set; } = "";

        public int TotalLoansTaken { get; set; }

        public int ActiveLoans { get; set; }

        public decimal TotalOutstandingAmount { get; set; }

        public decimal TotalSanctionedAmount { get; set; }

        public int LatePaymentsCount { get; set; }

        public int DefaultedLoans { get; set; }

        public int OnTimePayments { get; set; }

        public string CreditScoreBand { get; set; } = "";

        public DateTime LastCreditCheck { get; set; }

        public string ExistingLoansDetails { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}