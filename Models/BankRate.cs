using System;
using System.ComponentModel.DataAnnotations;

namespace LoanDefaultSystem.Models
{
    public class BankRate
    {
        [Key]
        public int Id { get; set; }

        public string RateType { get; set; } = "";

        public string Category { get; set; } = "";

        public decimal InterestRate { get; set; }

        public decimal SeniorCitizenRate { get; set; }

        public DateTime EffectiveFrom { get; set; }

        public DateTime? EffectiveTo { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}