using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LoanDefaultSystem.Models
{
    public class LoanApplicationRequest
    {
        [Key]
        public int Id { get; set; }

        public int CustomerId { get; set; }

        public decimal LoanAmount { get; set; }

        public int LoanTermMonths { get; set; }

        public string LoanPurpose { get; set; } = "";

        public string Status { get; set; } = "Pending";

        public decimal SuggestedInterestRate { get; set; }

        public decimal MonthlyEMI { get; set; }

        public int PredictionId { get; set; }

        public string OfficerNotes { get; set; } = "";

        public DateTime AppliedDate { get; set; } = DateTime.Now;

        public DateTime? ReviewedDate { get; set; }

        public DateTime? ApprovedDate { get; set; }

        public string RejectionReason { get; set; } = "";

        [ForeignKey("CustomerId")]
        public virtual BankCustomer? Customer { get; set; }
    }
}