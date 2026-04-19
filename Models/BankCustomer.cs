using System;
using System.ComponentModel.DataAnnotations;

namespace LoanDefaultSystem.Models
{
    public class BankCustomer
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = "";

        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required]
        public string FullName { get; set; } = "";

        public string BankAccountNumber { get; set; } = "";
        public string IFSCode { get; set; } = "";
        public decimal AnnualIncome { get; set; }
        public string JobTitle { get; set; } = "";
        public string CompanyName { get; set; } = "";
        public string EmploymentType { get; set; } = "";
        public int NumberOfDependents { get; set; }
        public string MaritalStatus { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public string Address { get; set; } = "";
        public string PANNumber { get; set; } = "";
        public DateTime DateOfBirth { get; set; }
        public bool HasBankAccount { get; set; }
        public bool IsVerified { get; set; }
        public bool IsApproved { get; set; }
        public string CreditScoreBand { get; set; } = "Fair";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public string CustomerEmail { get; set; } = "";
        public string CustomerFullName { get; set; } = "";
        public decimal TotalOutstandingAmount { get; set; }
        public int TotalLoansTaken { get; set; }
        public int ActiveLoans { get; set; }
        public int LatePaymentsCount { get; set; }
        public int DefaultedLoans { get; set; }
        public int OnTimePayments { get; set; }
        public DateTime LastCreditCheck { get; set; }
    }
}